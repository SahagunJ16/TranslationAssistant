using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Interfaces;
using TranslationAssistant.Core.Models;
using TranslationAssistant.Core.Results;

namespace TranslationAssistant.Application.Services;

public sealed partial class TranslationPipeline : ObservableObject, ITranslationPipeline, IDisposable
{
    private readonly ITextNormalizer _normalizer;
    private readonly IEnumerable<ITranslationProvider> _providers;
    private readonly IConfigurationService _configuration;
    private readonly IHistoryService _historyService;
    private readonly IDiagnosticsService _diagnostics;

    private Channel<string>? _captionChannel;
    private Task? _processingTask;
    private CancellationTokenSource? _pipelineCts;
    private CancellationTokenSource? _activeJobCts;
    private SynchronizationContext? _syncContext;
    
    private string _lastProcessedText = string.Empty;
    private string _lastTranslatedText = string.Empty;

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private int _queueLength;

    [ObservableProperty]
    private int _processedCount;

    [ObservableProperty]
    private DateTime? _lastCaptionTimestamp;

    [ObservableProperty]
    private string _activeOriginalText = string.Empty;

    [ObservableProperty]
    private string _activeTranslatedText = string.Empty;

    public event EventHandler<string>? TranslationCompleted;

    public TranslationPipeline(
        ITextNormalizer normalizer,
        IEnumerable<ITranslationProvider> providers,
        IConfigurationService configuration,
        IHistoryService historyService,
        IDiagnosticsService diagnostics)
    {
        _normalizer = normalizer;
        _providers = providers;
        _configuration = configuration;
        _historyService = historyService;
        _diagnostics = diagnostics;
    }

    public void Start()
    {
        if (IsRunning) return;

        _syncContext = SynchronizationContext.Current;

        _pipelineCts = new CancellationTokenSource();
        _captionChannel = Channel.CreateBounded<string>(new BoundedChannelOptions(10000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _processingTask = Task.Run(() => ProcessLoopAsync(_pipelineCts.Token));
        IsRunning = true;
        _diagnostics.LogInformation("Pipeline worker started.");
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _pipelineCts?.Cancel();
        _captionChannel?.Writer.Complete();
        _activeJobCts?.Cancel();

        IsRunning = false;
        QueueLength = 0;
        _diagnostics.LogInformation("Pipeline stopped.");
    }

    public void EnqueueCaption(string text)
    {
        if (!IsRunning || _captionChannel == null)
        {
            _diagnostics.LogWarning("Cannot enqueue: Pipeline is not running.");
            return;
        }

        if (_captionChannel.Writer.TryWrite(text))
        {
            QueueLength = _captionChannel.Reader.Count;
        }
    }

    private async Task ProcessLoopAsync(CancellationToken token)
    {
        if (_captionChannel == null) return;

        try
        {
            while (!token.IsCancellationRequested)
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                if (!string.IsNullOrEmpty(ActiveOriginalText))
                {
                    // Triggers finalization if no new caption text arrives within 2 seconds
                    timeoutCts.CancelAfter(TimeSpan.FromSeconds(2.0));
                }

                string captionText = string.Empty;
                bool isIdleFlush = false;

                try
                {
                    captionText = await _captionChannel.Reader.ReadAsync(timeoutCts.Token);
                }
                catch (OperationCanceledException)
                {
                    if (token.IsCancellationRequested) break;
                    isIdleFlush = true;
                }

                // --- Idle flush: finalize current entry without re-translating ---
                if (isIdleFlush)
                {
                    if (!string.IsNullOrEmpty(ActiveOriginalText))
                    {
                        await FinalizeCurrentCaptionAsync();
                    }
                    continue;
                }

                var currentQLen = _captionChannel.Reader.Count;
                var currentTs = DateTime.UtcNow;

                _syncContext?.Post(_ => 
                {
                    QueueLength = currentQLen;
                    LastCaptionTimestamp = currentTs;
                }, null);

                // Drain channel for fast-forwarding
                while (_captionChannel.Reader.TryRead(out var newerCaption))
                {
                    captionText = newerCaption;
                    var innerQLen = _captionChannel.Reader.Count;
                    var innerTs = DateTime.UtcNow;
                    _syncContext?.Post(_ => 
                    {
                        QueueLength = innerQLen;
                        LastCaptionTimestamp = innerTs;
                    }, null);
                }

                string textToTranslate = _normalizer.Normalize(captionText);

                if (string.IsNullOrWhiteSpace(textToTranslate))
                {
                    continue;
                }

                bool textChanged = !_normalizer.IsDuplicate(_lastProcessedText, textToTranslate);

                if (!textChanged)
                {
                    continue; // Skip re-translating the exact same text
                }

                var activeProviderKey = _configuration.GetValue("ActiveProvider", "OpenAI");
                var provider = _providers.FirstOrDefault(p => p.ProviderKey == activeProviderKey);

                if (provider == null) continue;

                _lastProcessedText = textToTranslate;
                _activeJobCts?.Cancel();
                _activeJobCts?.Dispose();
                _activeJobCts = CancellationTokenSource.CreateLinkedTokenSource(token);

                try
                {
                    var request = new TranslationRequest
                    {
                        OriginalText = textToTranslate,
                        SourceLanguage = _configuration.GetValue("SourceLanguage", "ja"),
                        TargetLanguage = _configuration.GetValue("TargetLanguage", "en")
                    };

                    _syncContext?.Post(_ => 
                    {
                        ActiveOriginalText = textToTranslate;
                    }, null);

                    var result = await provider.TranslateAsync(request, _activeJobCts.Token);

                    if (result.IsSuccess)
                    {
                        _lastTranslatedText = result.TranslatedText;
                        _syncContext?.Post(_ => 
                        {
                            ProcessedCount++;
                            ActiveTranslatedText = result.TranslatedText;
                        }, null);
                        
                        TranslationCompleted?.Invoke(this, _lastTranslatedText);
                        
                        // If EOS detected, finalize: save to DB and clear active memory so next sentence gets a new entry
                        if (_normalizer.HasEndOfSentence(textToTranslate))
                        {
                            await FinalizeCurrentCaptionAsync();
                        }
                    }
                    else 
                    {
                        _diagnostics.LogWarning($"Translation failed: {result.ErrorMessage}");
                    }
                }
                catch (OperationCanceledException)
                {
                    continue; 
                }
                catch (Exception ex)
                {
                    _diagnostics.LogError("Pipeline worker exception.", ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on stop
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Fatal error in ProcessLoopAsync: Loop crushed.", ex);
        }
    }

    private async Task FinalizeCurrentCaptionAsync()
    {
        string original = ActiveOriginalText;
        string translated = ActiveTranslatedText;

        if (string.IsNullOrWhiteSpace(original) || string.IsNullOrWhiteSpace(translated))
            return;

        try
        {
            var activeProviderKey = _configuration.GetValue("ActiveProvider", "OpenAI");
            var targetLang = _configuration.GetValue("TargetLanguage", "en");

            // Deduplication logic
            var latestEntry = await _historyService.GetLatestHistoryEntryAsync();
            if (latestEntry != null && IsDuplicateOrOverlap(original, latestEntry.OriginalText))
            {
                // It's a progressive duplicate or overlap, update the last row directly.
                await _historyService.UpsertTranslationAsync(
                    latestEntry.Id,
                    original,
                    translated,
                    targetLang,
                    activeProviderKey);
            }
            else
            {
                // New distinct row
                await _historyService.UpsertTranslationAsync(
                    Guid.NewGuid(),
                    original,
                    translated,
                    targetLang,
                    activeProviderKey);
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to save finalized caption to DB.", ex);
        }
        
        // Reset state so consecutive incoming sentences start fresh UI
        _syncContext?.Post(_ => 
        {
            ActiveOriginalText = string.Empty;
            ActiveTranslatedText = string.Empty;
        }, null);
        _lastProcessedText = string.Empty;
        _lastTranslatedText = string.Empty;
    }

    private bool IsDuplicateOrOverlap(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        
        // Start from trimming
        string ta = a.Trim();
        string tb = b.Trim();

        // Exact match or Prefix containment
        if (ta.StartsWith(tb, StringComparison.OrdinalIgnoreCase) || 
            tb.StartsWith(ta, StringComparison.OrdinalIgnoreCase))
            return true;

        // Similarity match (> 80% overlap like the reference app)
        int minLen = Math.Min(ta.Length, tb.Length);
        if (minLen < 3) return false;

        string subA = ta.Substring(0, minLen);
        string subB = tb.Substring(0, minLen);
        
        int matchCount = 0;
        for (int i = 0; i < minLen; i++)
        {
            if (subA[i] == subB[i]) matchCount++;
        }
        if ((double)matchCount / minLen > 0.8)
            return true;

        return false;
    }

    public void Dispose()
    {
        Stop();
        _pipelineCts?.Dispose();
        _activeJobCts?.Dispose();
    }
}
