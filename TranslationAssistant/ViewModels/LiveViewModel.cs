using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

public partial class LogCardViewModel : ObservableObject
{
    public HistoryEntry Entry { get; }

    [ObservableProperty]
    private bool _isLastItem;

    public LogCardViewModel(HistoryEntry entry, bool isLastItem = false)
    {
        Entry = entry;
        IsLastItem = isLastItem;
    }
}

public sealed partial class LiveViewModel : ObservableObject, IDisposable
{
    private readonly IOverlayService _overlayService;
    private readonly ICaptionCaptureService _captureService;
    private readonly IHistoryService _historyService;
    private readonly ISessionService _sessionService;
    private readonly IConfigurationService _configurationService;
    
    public ITranslationPipeline Pipeline { get; }

    private readonly DispatcherQueue? _dispatcherQueue;

    [ObservableProperty]
    private bool _isOverlayVisible;

    [ObservableProperty]
    private string _captureStatusMessage = string.Empty;

    [ObservableProperty]
    private string _currentSessionName = string.Empty;

    [ObservableProperty]
    private bool _showRecentTranslations = true;

    [ObservableProperty]
    private bool _isEditingSessionName = false;

    [ObservableProperty]
    private string _editingSessionName = string.Empty;

    public bool CanToggleCapture => _sessionService.CurrentSessionId.HasValue;

    public bool ShowEmptyState => !Pipeline.IsRunning;
    public bool ShowContent => Pipeline.IsRunning;

    public ObservableCollection<LogCardViewModel> RecentFinalizedCaptions { get; } = new();

    public LiveViewModel(
        IOverlayService overlayService,
        ITranslationPipeline pipeline,
        ICaptionCaptureService captureService,
        IHistoryService historyService,
        ISessionService sessionService,
        IConfigurationService configurationService)
    {
        _overlayService = overlayService;
        Pipeline = pipeline;
        _captureService = captureService;
        _historyService = historyService;
        _sessionService = sessionService;
        _configurationService = configurationService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _captureService.StatusMessageChanged += OnCaptureStatusMessageChanged;
        
        _historyService.HistoryEntryAdded += OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated += OnHistoryEntryUpdated;

        _sessionService.CurrentSessionChanged += OnCurrentSessionChanged;
        
        // Subscribe to overlay close events to update UI state
        _overlayService.CloseRequested += OnOverlayClosed;

        if (Pipeline is System.ComponentModel.INotifyPropertyChanged pipelineInpc)
        {
            pipelineInpc.PropertyChanged += OnPipelinePropertyChanged;
        }

        ShowRecentTranslations = _configurationService.GetValue("ShowRecentTranslations", true);
        
        // Initialize session UI - must happen after session is initialized on app launch
        System.Threading.Tasks.Task.Run(async () =>
        {
            await UpdateCurrentSessionNameAsync();
            LoadInitialHistory();
        });
    }

    private int GetDisplayedSentencesLimit()
    {
        var configService = (App.Current as App)?.Host.Services.GetService(typeof(IConfigurationService)) as IConfigurationService;
        return configService?.GetValue("DisplayedSentences", 5) ?? 5;
    }

    private async Task UpdateCurrentSessionNameAsync()
    {
        var currentSession = await _sessionService.GetCurrentSessionAsync();
        _dispatcherQueue?.TryEnqueue(() =>
        {
            CurrentSessionName = currentSession?.Name ?? "No active session";
        });
    }

    private void OnCurrentSessionChanged(object? sender, Core.Models.Session session)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            CurrentSessionName = session.Name;
            OnPropertyChanged(nameof(CanToggleCapture));
        });
    }

    private void UpdateLastItemFlag()
    {
        for (int i = 0; i < RecentFinalizedCaptions.Count; i++)
        {
            RecentFinalizedCaptions[i].IsLastItem = (i == RecentFinalizedCaptions.Count - 1);
        }
    }

    private void LoadInitialHistory()
    {
        // Load the last few entries on startup to populate the log cards
        System.Threading.Tasks.Task.Run(async () =>
        {
            int limit = GetDisplayedSentencesLimit();
            var currentSessionId = _sessionService.CurrentSessionId;
            var history = await _historyService.GetHistoryAsync(currentSessionId, 0, limit);
            _dispatcherQueue?.TryEnqueue(() =>
            {
                foreach (var entry in history.OrderBy(e => e.Timestamp))
                {
                    RecentFinalizedCaptions.Insert(0, new LogCardViewModel(entry));
                }
                UpdateLastItemFlag();
            });
        });
    }

    private void OnHistoryEntryAdded(object? sender, HistoryEntry entry)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            // Only show entries from the current session
            if (_sessionService.CurrentSessionId.HasValue && entry.SessionId != _sessionService.CurrentSessionId.Value)
                return;

            int limit = GetDisplayedSentencesLimit();
            RecentFinalizedCaptions.Insert(0, new LogCardViewModel(entry));
            while (RecentFinalizedCaptions.Count > limit)
            {
                RecentFinalizedCaptions.RemoveAt(RecentFinalizedCaptions.Count - 1);
            }
            UpdateLastItemFlag();
        });
    }

    private void OnHistoryEntryUpdated(object? sender, HistoryEntry entry)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            var existing = RecentFinalizedCaptions.FirstOrDefault(e => e.Entry.Id == entry.Id);
            if (existing != null)
            {
                var index = RecentFinalizedCaptions.IndexOf(existing);
                RecentFinalizedCaptions[index] = new LogCardViewModel(entry, existing.IsLastItem); // Trigger UI update for the whole card
            }
            else
            {
                int limit = GetDisplayedSentencesLimit();
                // If it isn't in our recent list, just add it to the top
                RecentFinalizedCaptions.Insert(0, new LogCardViewModel(entry));
                while (RecentFinalizedCaptions.Count > limit)
                {
                    RecentFinalizedCaptions.RemoveAt(RecentFinalizedCaptions.Count - 1);
                }
                UpdateLastItemFlag();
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
                ToggleCaptureCommand.NotifyCanExecuteChanged();
            });
        }
    }

    [RelayCommand(CanExecute = nameof(CanToggleCapture))]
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

    // --- Session Name Editing ---

    [RelayCommand]
    private void StartEditSessionName()
    {
        EditingSessionName = CurrentSessionName;
        IsEditingSessionName = true;
    }

    [RelayCommand]
    private async Task ConfirmEditSessionNameAsync()
    {
        if (string.IsNullOrWhiteSpace(EditingSessionName))
            return;

        try
        {
            var currentSession = await _sessionService.GetCurrentSessionAsync();
            if (currentSession != null)
            {
                await _sessionService.UpdateSessionNameAsync(currentSession.Id, EditingSessionName.Trim());
                CurrentSessionName = EditingSessionName.Trim();
            }
            IsEditingSessionName = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to update session name: {ex.Message}");
            IsEditingSessionName = false;
        }
    }

    [RelayCommand]
    private void CancelEditSessionName()
    {
        IsEditingSessionName = false;
        EditingSessionName = string.Empty;
    }

    private void OnOverlayClosed(object? sender, EventArgs e)
    {
        _dispatcherQueue?.TryEnqueue(() => IsOverlayVisible = false);
    }

    public void Dispose()
    {
        _captureService.StatusMessageChanged -= OnCaptureStatusMessageChanged;
        _historyService.HistoryEntryAdded -= OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated -= OnHistoryEntryUpdated;
        _sessionService.CurrentSessionChanged -= OnCurrentSessionChanged;
        _overlayService.CloseRequested -= OnOverlayClosed;

        if (Pipeline is System.ComponentModel.INotifyPropertyChanged pipelineInpc)
        {
            pipelineInpc.PropertyChanged -= OnPipelinePropertyChanged;
        }
    }
}
