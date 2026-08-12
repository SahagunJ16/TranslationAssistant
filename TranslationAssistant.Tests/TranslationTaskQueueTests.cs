using TranslationAssistant.Application.Services;

namespace TranslationAssistant.Tests;

/// <summary>
/// The queue implements latest-wins dispatch. While a speaker is mid-sentence the pipeline enqueues a
/// translation per growth step; whichever finishes first must cancel every older in-flight request so a
/// stale translation can never overwrite a newer one.
/// </summary>
public class TranslationTaskQueueTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private sealed class Recorder
    {
        private readonly List<(string Original, string Translated, bool IsChoke)> _entries = new();
        private readonly SemaphoreSlim _signal = new(0);

        public IReadOnlyList<(string Original, string Translated, bool IsChoke)> Entries
        {
            get { lock (_entries) return _entries.ToList(); }
        }

        public Task Handle(string original, string translated, bool isChoke)
        {
            lock (_entries) _entries.Add((original, translated, isChoke));
            _signal.Release();
            return Task.CompletedTask;
        }

        public async Task<bool> WaitForCompletionAsync() => await _signal.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Enqueue_SingleTask_ReportsOriginalTranslationAndChokeFlag()
    {
        var queue = new TranslationTaskQueue();
        var recorder = new Recorder();
        queue.OnTranslationFinishedAsync += recorder.Handle;

        queue.Enqueue(_ => Task.FromResult(("こんにちは。", true)), "Hello there.");

        Assert.True(await recorder.WaitForCompletionAsync(), "translation never reported");
        var entry = Assert.Single(recorder.Entries);
        Assert.Equal("Hello there.", entry.Original);
        Assert.Equal("こんにちは。", entry.Translated);
        Assert.True(entry.IsChoke);
    }

    [Fact]
    public async Task Enqueue_NewerTaskFinishesFirst_CancelsOlderTask()
    {
        var queue = new TranslationTaskQueue();
        var recorder = new Recorder();
        queue.OnTranslationFinishedAsync += recorder.Handle;

        var olderStarted = new TaskCompletionSource();
        var olderObservedCancellation = new TaskCompletionSource<bool>();

        // Older task hangs until cancelled, standing in for a slow API call.
        queue.Enqueue(async ct =>
        {
            olderStarted.SetResult();
            try
            {
                await Task.Delay(System.Threading.Timeout.Infinite, ct);
            }
            catch (OperationCanceledException)
            {
                olderObservedCancellation.SetResult(true);
                throw;
            }

            return ("stale translation", false);
        }, "The quick");

        await olderStarted.Task.WaitAsync(Timeout);

        // Newer task for the grown sentence completes immediately.
        queue.Enqueue(_ => Task.FromResult(("fresh translation", true)), "The quick brown fox.");

        Assert.True(await recorder.WaitForCompletionAsync(), "newer translation never reported");
        Assert.True(await olderObservedCancellation.Task.WaitAsync(Timeout), "older task was not cancelled");

        var entry = Assert.Single(recorder.Entries);
        Assert.Equal("The quick brown fox.", entry.Original);
        Assert.Equal("fresh translation", entry.Translated);
    }

    [Fact]
    public async Task Enqueue_CancelledOlderTask_NeverReportsItsResult()
    {
        var queue = new TranslationTaskQueue();
        var recorder = new Recorder();
        queue.OnTranslationFinishedAsync += recorder.Handle;

        var release = new TaskCompletionSource();
        var olderStarted = new TaskCompletionSource();

        queue.Enqueue(async ct =>
        {
            olderStarted.SetResult();
            await release.Task.WaitAsync(ct);
            return ("stale translation", false);
        }, "older");

        await olderStarted.Task.WaitAsync(Timeout);
        queue.Enqueue(_ => Task.FromResult(("fresh translation", false)), "newer");

        Assert.True(await recorder.WaitForCompletionAsync(), "newer translation never reported");

        // Releasing the gate must not resurrect the superseded translation.
        release.TrySetResult();
        await Task.Delay(200);

        var entry = Assert.Single(recorder.Entries);
        Assert.Equal("fresh translation", entry.Translated);
        Assert.DoesNotContain(recorder.Entries, e => e.Translated == "stale translation");
    }

    [Fact]
    public async Task Enqueue_SequentialTasks_ReportEachResultInOrder()
    {
        var queue = new TranslationTaskQueue();
        var recorder = new Recorder();
        queue.OnTranslationFinishedAsync += recorder.Handle;

        // Each finishes before the next is enqueued, so nothing is superseded.
        queue.Enqueue(_ => Task.FromResult(("one", true)), "first");
        Assert.True(await recorder.WaitForCompletionAsync(), "first translation never reported");

        queue.Enqueue(_ => Task.FromResult(("two", true)), "second");
        Assert.True(await recorder.WaitForCompletionAsync(), "second translation never reported");

        Assert.Equal(new[] { "one", "two" }, recorder.Entries.Select(e => e.Translated));
    }

    [Fact]
    public async Task Output_ReflectsMostRecentCompletedTranslation()
    {
        var queue = new TranslationTaskQueue();
        var recorder = new Recorder();
        queue.OnTranslationFinishedAsync += recorder.Handle;

        queue.Enqueue(_ => Task.FromResult(("latest", true)), "source");

        Assert.True(await recorder.WaitForCompletionAsync(), "translation never reported");
        Assert.Equal("latest", queue.Output.translatedText);
        Assert.True(queue.Output.isChoke);
    }
}
