using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Core.Models;
using Interop.UIAutomationClient;

namespace TranslationAssistant.Infrastructure.CaptionCapture;

public sealed class WindowsLiveCaptionsCaptureService : ICaptionCaptureService, IDisposable
{
    private readonly ITranslationPipeline _pipeline;
    private readonly IDiagnosticsService _diagnostics;
    
    private CancellationTokenSource? _captureCts;
    private Task? _captureTask;

    public event EventHandler<string>? StatusMessageChanged;

    public WindowsLiveCaptionsCaptureService(ITranslationPipeline pipeline, IDiagnosticsService diagnostics)
    {
        _pipeline = pipeline;
        _diagnostics = diagnostics;
    }

    public void StartCapture()
    {
        if (_captureCts != null) return; // Already running

        _captureCts = new CancellationTokenSource();
        _captureTask = Task.Run(() => CaptureLoopAsync(_captureCts.Token), _captureCts.Token);
        _diagnostics.LogInformation("Live Captions capture started.");
        StatusMessageChanged?.Invoke(this, "Connecting to Live Captions...");
    }

    public void StopCapture()
    {
        if (_captureCts != null)
        {
            _captureCts.Cancel();
            _captureCts.Dispose();
            _captureCts = null;
            _diagnostics.LogInformation("Live Captions capture stopped.");
            StatusMessageChanged?.Invoke(this, string.Empty);
        }
    }

    private async Task CaptureLoopAsync(CancellationToken token)
    {
        IUIAutomation? automation = null;
        try
        {
            automation = new CUIAutomation();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to initialize UIAutomation. Capture cannot proceed.", ex);
            return;
        }

        string lastCaption = string.Empty;

        while (!token.IsCancellationRequested)
        {
            try
            {
                var processes = Process.GetProcessesByName("LiveCaptions");
                if (processes.Length == 0)
                {
                    StatusMessageChanged?.Invoke(this, "⚠️ Live Captions is not running. Please press Windows logo key + Ctrl + L.");
                    _diagnostics.LogWarning("Live Captions is not running. Please start it (Win + Ctrl + L).");
                    await Task.Delay(5000, token); // Poll slower when not found
                    continue;
                }

                StatusMessageChanged?.Invoke(this, string.Empty); // Clear warning

                var process = processes[0];
                var condition = automation.CreatePropertyCondition(UIA_PropertyIds.UIA_ProcessIdPropertyId, process.Id);
                var root = automation.GetRootElement();
                
                var window = root.FindFirst(TreeScope.TreeScope_Children, condition);

                if (window == null)
                {
                    await Task.Delay(2000, token);
                    continue;
                }

                var idCondition = automation.CreatePropertyCondition(UIA_PropertyIds.UIA_AutomationIdPropertyId, "CaptionsTextBlock");
                var textBlock = window.FindFirst(TreeScope.TreeScope_Descendants, idCondition);

                if (textBlock != null)
                {
                    string fullText = textBlock.CurrentName;
                    string activeSentence = ExtractLastSentence(fullText);
                    
                    if (!string.IsNullOrWhiteSpace(activeSentence) && activeSentence != lastCaption)
                    {
                        _pipeline.EnqueueCaption(activeSentence);
                        lastCaption = activeSentence;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _diagnostics.LogError("Live Captions UIAutomation scrape error.", ex);
            }

            // Rapid polling when actively reading
            try
            {
                await Task.Delay(250, token);
            }
            catch (OperationCanceledException) { break; }
        }
    }

    private string ExtractLastSentence(string fullText)
    {
        if (string.IsNullOrWhiteSpace(fullText)) return string.Empty;

        char[] eosMarks = new[] { '.', '?', '!', '。', '！', '？' };

        int searchEndIndex = fullText.Length - 1;
        if (eosMarks.Contains(fullText[searchEndIndex]))
        {
            searchEndIndex--;
        }

        if (searchEndIndex < 0) return fullText;

        int lastEosIndex = fullText.LastIndexOfAny(eosMarks, searchEndIndex);
        if (lastEosIndex == -1)
        {
            return fullText;
        }

        return fullText.Substring(lastEosIndex + 1).TrimStart();
    }

    public void Dispose()
    {
        StopCapture();
    }
}
