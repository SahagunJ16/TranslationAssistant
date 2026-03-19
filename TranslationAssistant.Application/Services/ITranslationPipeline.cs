using System;
using System.ComponentModel;
using System.Threading;

namespace TranslationAssistant.Application.Services;

public interface ITranslationPipeline : INotifyPropertyChanged
{
    bool IsRunning { get; }
    int QueueLength { get; }
    int ProcessedCount { get; }
    DateTime? LastCaptionTimestamp { get; }

    string ActiveOriginalText { get; }
    string ActiveTranslatedText { get; }

    void Start();
    void Stop();
    void EnqueueCaption(string text);

    event EventHandler<string>? TranslationCompleted;
}
