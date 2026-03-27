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
using TranslationAssistant.Core.Utils;

namespace TranslationAssistant.Application.Services;

public sealed partial class TranslationPipeline : ObservableObject, ITranslationPipeline, IDisposable
{
    private readonly ITextNormalizer _normalizer;
    private readonly IEnumerable<ITranslationProvider> _providers;
    private readonly IConfigurationService _configuration;
    private readonly IHistoryService _historyService;
    private readonly IDiagnosticsService _diagnostics;
    private readonly ISessionService _sessionService;

    private Channel<string>? _captionChannel;
    private Task? _processingTask;
    private CancellationTokenSource? _pipelineCts;
    private SynchronizationContext? _syncContext;
    
    private readonly TranslationTaskQueue _taskQueue;
    private int _syncCount = 0;

    /// <summary>
    /// Last source string we sent to <see cref="DispatchTranslation"/>. Used to avoid re-calling the API on
    /// idle timeouts when Live Captions has not produced new text (same string would still incur cost and LLM variance).
    /// </summary>
    private string _lastDispatchedOriginal = string.Empty;

    // Memory to handle IsOverwrite properly across task completion
    private string _activeOriginalText = string.Empty;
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
    private string _activeTranslatedText = string.Empty;

    public string ActiveOriginalText
    {
        get => _activeOriginalText;
        private set => SetProperty(ref _activeOriginalText, value);
    }

    public event EventHandler<string>? TranslationCompleted;

    public TranslationPipeline(
        ITextNormalizer normalizer,
        IEnumerable<ITranslationProvider> providers,
        IConfigurationService configuration,
        IHistoryService historyService,
        IDiagnosticsService diagnostics,
        ISessionService sessionService)
    {
        _normalizer = normalizer;
        _providers = providers;
        _configuration = configuration;
        _historyService = historyService;
        _diagnostics = diagnostics;
        _sessionService = sessionService;

        _taskQueue = new TranslationTaskQueue();
        _taskQueue.OnTranslationFinishedAsync += HandleTranslationFinishedAsync;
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

        _syncCount = 0;
        _lastDispatchedOriginal = string.Empty;
        _processingTask = Task.Run(() => ProcessLoopAsync(_pipelineCts.Token));
        IsRunning = true;
        _diagnostics.LogInformation("Pipeline worker started.");
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _pipelineCts?.Cancel();
        _captionChannel?.Writer.Complete();

        _lastDispatchedOriginal = string.Empty;
        IsRunning = false;
        QueueLength = 0;
        _diagnostics.LogInformation("Pipeline stopped.");
    }

    public void EnqueueCaption(string text)
    {
        if (!IsRunning || _captionChannel == null)
            return;

        if (_captionChannel.Writer.TryWrite(text))
            QueueLength = _captionChannel.Reader.Count;
    }

    private async Task ProcessLoopAsync(CancellationToken token)
    {
        if (_captionChannel == null) return;

        try
        {
            while (!token.IsCancellationRequested)
            {
                int maxIdleInterval = _configuration.GetValue("MaxIdleInterval", 50); // 50 loops * 25ms = 1250ms
                int maxSyncInterval = _configuration.GetValue("MaxSyncInterval", 3);
                
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                if (!string.IsNullOrEmpty(ActiveOriginalText))
                {
                    timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(maxIdleInterval * 25));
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

                if (isIdleFlush)
                {
                    // Speaker paused / no new captions: optionally flush once per stable source string.
                    // Without this check, the idle timeout (~MaxIdleInterval*25ms) re-dispatches forever for the
                    // same text → repeated API calls and drifting translations for identical source.
                    if (!string.IsNullOrEmpty(ActiveOriginalText) &&
                        !string.Equals(ActiveOriginalText, _lastDispatchedOriginal, StringComparison.Ordinal))
                    {
                        DispatchTranslation(ActiveOriginalText, isEOS: false);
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

                // Drain queue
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

                string normalizedText = _normalizer.Normalize(captionText);
                if (string.IsNullOrWhiteSpace(normalizedText)) continue;
                
                // Similar to original caption extraction:
                // Only consider the last segment (after the last punctuation of earlier segments)
                // For simplicity in core, let's assume `normalizedText` is indeed the active segment.
                
                if (string.Equals(ActiveOriginalText, normalizedText, StringComparison.Ordinal))
                {
                    continue; // Idle count naturally handled by the timeout above
                }
                
                _syncContext?.Post(_ => ActiveOriginalText = normalizedText, null);

                bool isEOS = TextUtil.PUNC_EOS.Any(p => normalizedText.EndsWith(p));

                if (isEOS)
                {
                    _syncCount = 0;
                    DispatchTranslation(ActiveOriginalText, isEOS: true);
                }
                else if (normalizedText.Length >= TextUtil.SHORT_THRESHOLD)
                {
                    _syncCount++;
                }

                if (_syncCount > maxSyncInterval)
                {
                    _syncCount = 0;
                    DispatchTranslation(ActiveOriginalText, isEOS: false);
                }
            }
        }
        catch (OperationCanceledException) {}
        catch (Exception ex)
        {
            _diagnostics.LogError("Fatal error in ProcessLoopAsync", ex);
        }
    }

    private void DispatchTranslation(string textToTranslate, bool isEOS)
    {
        var activeProviderKey = _configuration.GetValue("ActiveProvider", "OpenAI");
        var provider = _providers.FirstOrDefault(p => p.ProviderKey == activeProviderKey);
        
        if (provider == null || string.IsNullOrWhiteSpace(textToTranslate)) return;

        _lastDispatchedOriginal = textToTranslate;

        var sourceLang = _configuration.GetValue("SourceLanguage", "ja");
        var targetLang = _configuration.GetValue("TargetLanguage", "en");

        _taskQueue.Enqueue(async (ct) =>
        {
            var contextEntries = new List<(string OriginalText, string TranslatedText)>();

            bool contextAware = _configuration.GetValue("ContextAware", false);
            int numContexts = _configuration.GetValue("NumContexts", 2);

            if (contextAware && numContexts > 0)
            {
                var currentSessionId = _sessionService.CurrentSessionId;
                // Filter by current session ONLY when context-aware is enabled
                var history = await _historyService.GetHistoryAsync(currentSessionId, 0, numContexts);
                var validHistory = history
                    .Where(h => !h.TranslatedText.Contains("[ERROR]") && !h.TranslatedText.Contains("[WARNING]"))
                    .OrderBy(h => h.Timestamp)
                    .Select(h => (h.OriginalText, h.TranslatedText))
                    .ToList();
                
                contextEntries.AddRange(validHistory);
            }

            var request = new TranslationRequest
            {
                OriginalText = textToTranslate,
                SourceLanguage = sourceLang,
                TargetLanguage = targetLang,
                ContextEntries = contextEntries
            };

            var result = await provider.TranslateAsync(request, ct);
            if (result.IsSuccess)
                return (result.TranslatedText, isEOS);
            
            return ($"[ERROR] {result.ErrorMessage}", isEOS);
            
        }, textToTranslate);
    }

    private async Task<bool> HandleTranslationFinishedAsync(string original, string translated, bool isChoke)
    {
        _lastTranslatedText = translated;
        _syncContext?.Post(_ => 
        {
            ProcessedCount++;
            ActiveTranslatedText = translated;
        }, null);
        
        TranslationCompleted?.Invoke(this, translated);

        var activeProviderKey = _configuration.GetValue("ActiveProvider", "OpenAI");
        var targetLang = _configuration.GetValue("TargetLanguage", "en");

        try
        {
            var currentSessionId = _sessionService.CurrentSessionId;
            if (currentSessionId == null)
            {
                _diagnostics.LogWarning("No active session; translation not saved.");
                return true;
            }

            var latestEntry = await _historyService.GetLatestHistoryEntryAsync(currentSessionId);
            bool isOverwrite = false;

            if (latestEntry != null)
            {
                double sim = TextUtil.Similarity(original, latestEntry.OriginalText);
                if (sim > TextUtil.SIM_THRESHOLD || original.StartsWith(latestEntry.OriginalText))
                {
                    isOverwrite = true;
                }
            }

            if (isOverwrite && latestEntry != null)
            {
                await _historyService.UpsertTranslationAsync(
                    latestEntry.Id,
                    currentSessionId.Value,
                    original,
                    translated,
                    targetLang,
                    activeProviderKey);
            }
            else
            {
                await _historyService.UpsertTranslationAsync(
                    Guid.NewGuid(),
                    currentSessionId.Value,
                    original,
                    translated,
                    targetLang,
                    activeProviderKey);
            }
            
            if (isChoke)
            {
                // Clear dispatch memory on the pipeline side immediately so idle loop cannot repeat-send.
                _lastDispatchedOriginal = string.Empty;
                // Sequence finished, reset state so the next word starts a new row.
                _syncContext?.Post(_ =>
                {
                    ActiveOriginalText = string.Empty;
                    ActiveTranslatedText = string.Empty;
                }, null);
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to log translation to history.", ex);
        }

        return true;
    }

    public void Dispose()
    {
        Stop();
        _pipelineCts?.Dispose();
    }
}
