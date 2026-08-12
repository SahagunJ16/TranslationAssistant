using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TranslationAssistant.Application.Services;

public class TranslationTaskQueue
{
    private readonly object _lock = new object();
    private readonly List<TranslationTask> _tasks;

    public (string translatedText, bool isChoke) Output { get; private set; }

    public event Func<string, string, bool, Task>? OnTranslationFinishedAsync;

    public TranslationTaskQueue()
    {
        _tasks = new List<TranslationTask>();
        Output = (string.Empty, false);
    }

    public void Enqueue(Func<CancellationToken, Task<(string, bool)>> worker, string originalText)
    {
        var newTranslationTask = new TranslationTask(worker, originalText, new CancellationTokenSource());
        lock (_lock)
        {
            _tasks.Add(newTranslationTask);
        }

        newTranslationTask.Task.ContinueWith(
            task => OnTaskCompletedAsync(newTranslationTask),
            TaskContinuationOptions.OnlyOnRanToCompletion
        );
    }

    private async Task OnTaskCompletedAsync(TranslationTask translationTask)
    {
        lock (_lock)
        {
            var index = _tasks.IndexOf(translationTask);
            if (index == -1) return; // Already removed

            // Cancel earlier / older tasks that haven't finished yet
            for (int i = 0; i < index; i++)
            {
                _tasks[i].CTS.Cancel();
            }

            // Remove this task and all older tasks from tracking
            for (int i = index; i >= 0; i--)
            {
                _tasks.RemoveAt(i);
            }
        }

        Output = translationTask.Task.Result;
        var translatedText = Output.translatedText;

        if (OnTranslationFinishedAsync != null)
        {
            // The pipeline will determine if this is an overwrite
            await OnTranslationFinishedAsync(translationTask.OriginalText, translatedText, Output.isChoke);
        }
    }
}

public class TranslationTask
{
    public Task<(string, bool)> Task { get; }
    public string OriginalText { get; }
    public CancellationTokenSource CTS { get; }

    public TranslationTask(Func<CancellationToken, Task<(string, bool)>> worker,
        string originalText, CancellationTokenSource cts)
    {
        Task = worker(cts.Token);
        OriginalText = originalText;
        CTS = cts;
    }
}
