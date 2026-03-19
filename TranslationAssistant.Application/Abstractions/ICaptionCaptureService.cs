using System;

namespace TranslationAssistant.Application.Abstractions;

public interface ICaptionCaptureService
{
    void StartCapture();
    void StopCapture();
    event EventHandler<string>? StatusMessageChanged;
}
