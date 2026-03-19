using System;
using System.Threading;
using System.Threading.Tasks;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Infrastructure.CaptionCapture;

public sealed class MockCaptionCaptureService : ICaptionCaptureService, IDisposable
{
    private readonly ITranslationPipeline _pipeline;
    private readonly IDiagnosticsService _diagnostics;
    private CancellationTokenSource? _captureCts;
    private Task? _captureTask;

    public event EventHandler<string>? StatusMessageChanged;

    public MockCaptionCaptureService(ITranslationPipeline pipeline, IDiagnosticsService diagnostics)
    {
        _pipeline = pipeline;
        _diagnostics = diagnostics;
    }

    public void StartCapture()
    {
        if (_captureCts != null) return; // Already running

        _captureCts = new CancellationTokenSource();
        _captureTask = Task.Run(() => CaptureLoopAsync(_captureCts.Token), _captureCts.Token);
        _diagnostics.LogInformation("Mock capture started.");
        StatusMessageChanged?.Invoke(this, "Mock Capture Active");
    }

    public void StopCapture()
    {
        if (_captureCts != null)
        {
            _captureCts.Cancel();
            _captureCts.Dispose();
            _captureCts = null;
            _diagnostics.LogInformation("Mock capture stopped.");
            StatusMessageChanged?.Invoke(this, string.Empty);
        }
    }

    private async Task CaptureLoopAsync(CancellationToken token)
    {
        // Simulate captions coming in chunks over time to test latest-wins behavior
        string[] phrases = { "こんにちは", "こんにちは世界", "こんにちは世界！" };
        int i = 0;

        try
        {
            while (!token.IsCancellationRequested)
            {
                var phrase = phrases[i % phrases.Length];
                
                var msg = new CaptionGeneratedMessage
                {
                    Text = phrase,
                    Timestamp = DateTime.UtcNow
                };

                // Fire and forget, UI wouldn't block the OS caption pipeline
                _pipeline.EnqueueCaption(phrase);

                i++;
                await Task.Delay(1500, token); // Spawn a new caption every 1.5s
            }
        }
        catch (OperationCanceledException)
        {
            // Expected
        }
    }

    public void Dispose()
    {
        StopCapture();
    }
}
