using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

public sealed partial class LiveViewModel : ObservableObject, IDisposable
{
    private readonly IOverlayService _overlayService;
    private readonly ICaptionCaptureService _captureService;
    private readonly IHistoryService _historyService;
    
    public ITranslationPipeline Pipeline { get; }

    private readonly DispatcherQueue? _dispatcherQueue;

    [ObservableProperty]
    private bool _isOverlayVisible;

    [ObservableProperty]
    private string _captureStatusMessage = string.Empty;

    public bool ShowEmptyState => !Pipeline.IsRunning;
    public bool ShowContent => Pipeline.IsRunning;

    public ObservableCollection<HistoryEntry> RecentFinalizedCaptions { get; } = new();

    public LiveViewModel(
        IOverlayService overlayService,
        ITranslationPipeline pipeline,
        ICaptionCaptureService captureService,
        IHistoryService historyService)
    {
        _overlayService = overlayService;
        Pipeline = pipeline;
        _captureService = captureService;
        _historyService = historyService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _captureService.StatusMessageChanged += OnCaptureStatusMessageChanged;
        
        _historyService.HistoryEntryAdded += OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated += OnHistoryEntryUpdated;

        if (Pipeline is System.ComponentModel.INotifyPropertyChanged pipelineInpc)
        {
            pipelineInpc.PropertyChanged += OnPipelinePropertyChanged;
        }

        LoadInitialHistory();
    }

    private int GetDisplayedSentencesLimit()
    {
        var configService = (App.Current as App)?.Host.Services.GetService(typeof(IConfigurationService)) as IConfigurationService;
        return configService?.GetValue("DisplayedSentences", 5) ?? 5;
    }

    private void LoadInitialHistory()
    {
        // Load the last few entries on startup to populate the log cards
        System.Threading.Tasks.Task.Run(async () =>
        {
            int limit = GetDisplayedSentencesLimit();
            var history = await _historyService.GetHistoryAsync(0, limit);
            _dispatcherQueue?.TryEnqueue(() =>
            {
                foreach (var entry in history.OrderBy(e => e.Timestamp))
                {
                    RecentFinalizedCaptions.Insert(0, entry);
                }
            });
        });
    }

    private void OnHistoryEntryAdded(object? sender, HistoryEntry entry)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            int limit = GetDisplayedSentencesLimit();
            RecentFinalizedCaptions.Insert(0, entry);
            while (RecentFinalizedCaptions.Count > limit)
            {
                RecentFinalizedCaptions.RemoveAt(RecentFinalizedCaptions.Count - 1);
            }
        });
    }

    private void OnHistoryEntryUpdated(object? sender, HistoryEntry entry)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            var existing = RecentFinalizedCaptions.FirstOrDefault(e => e.Id == entry.Id);
            if (existing != null)
            {
                var index = RecentFinalizedCaptions.IndexOf(existing);
                RecentFinalizedCaptions[index] = entry; // Trigger UI update for the whole card
            }
            else
            {
                int limit = GetDisplayedSentencesLimit();
                // If it isn't in our recent list, just add it to the top
                RecentFinalizedCaptions.Insert(0, entry);
                while (RecentFinalizedCaptions.Count > limit)
                {
                    RecentFinalizedCaptions.RemoveAt(RecentFinalizedCaptions.Count - 1);
                }
            }
        });
    }

    private void OnCaptureStatusMessageChanged(object? sender, string message)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            CaptureStatusMessage = message;
        });
    }

    private void OnPipelinePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ITranslationPipeline.IsRunning))
        {
            _dispatcherQueue?.TryEnqueue(() =>
            {
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(ShowContent));
            });
        }
    }

    [RelayCommand]
    public void ToggleCapture()
    {
        if (Pipeline.IsRunning)
        {
            _captureService.StopCapture();
            Pipeline.Stop();
        }
        else
        {
            Pipeline.Start();
            _captureService.StartCapture();
        }
    }

    [RelayCommand]
    public void ToggleOverlay()
    {
        if (_overlayService.IsVisible)
        {
            _overlayService.Hide();
            IsOverlayVisible = false;
        }
        else
        {
            _overlayService.Show();
            IsOverlayVisible = true;
        }
    }

    public void Dispose()
    {
        _captureService.StatusMessageChanged -= OnCaptureStatusMessageChanged;
        _historyService.HistoryEntryAdded -= OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated -= OnHistoryEntryUpdated;

        if (Pipeline is System.ComponentModel.INotifyPropertyChanged pipelineInpc)
        {
            pipelineInpc.PropertyChanged -= OnPipelinePropertyChanged;
        }
    }
}
