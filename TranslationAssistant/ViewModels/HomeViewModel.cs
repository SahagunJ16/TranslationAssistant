using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

public partial class SessionCardViewModel : ObservableObject
{
    public Guid Id { get; }
    public string Name { get; }
    public DateTime StartedAt { get; }
    public int EntryCount { get; set; }
    public string FormattedDate => StartedAt.ToLocalTime().ToString("MMM dd, yyyy");

    public SessionCardViewModel(Session session, int entryCount)
    {
        Id = session.Id;
        Name = session.Name;
        StartedAt = session.StartedAt;
        EntryCount = entryCount;
    }
}

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly ISessionService _sessionService;
    private readonly IHistoryService _historyService;
    private readonly INavigationService _navigationService;
    private readonly DispatcherQueue? _dispatcherQueue;

    [ObservableProperty]
    private bool _isLoading = true;

    public ObservableCollection<SessionCardViewModel> RecentSessions { get; } = new();

    public HomeViewModel(
        ISessionService sessionService,
        IHistoryService historyService,
        INavigationService navigationService)
    {
        _sessionService = sessionService;
        _historyService = historyService;
        _navigationService = navigationService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _ = LoadRecentSessionsAsync();
    }

    private async Task LoadRecentSessionsAsync()
    {
        try
        {
            IsLoading = true;

            var sessions = await _sessionService.GetAllSessionsAsync();
            
            // Get entry counts for each session
            var sessionCards = new List<SessionCardViewModel>();
            foreach (var session in sessions.OrderByDescending(s => s.StartedAt))
            {
                var hasHistory = await _sessionService.SessionHasHistoryAsync(session.Id);
                if (hasHistory)
                {
                    var history = await _historyService.GetHistoryAsync(session.Id, 0, 1000);
                    sessionCards.Add(new SessionCardViewModel(session, history.Count));
                }
            }

            _dispatcherQueue?.TryEnqueue(() =>
            {
                RecentSessions.Clear();
                foreach (var card in sessionCards.Take(10)) // Show up to 10 recent sessions
                {
                    RecentSessions.Add(card);
                }
                IsLoading = false;
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load recent sessions: {ex.Message}");
            _dispatcherQueue?.TryEnqueue(() => IsLoading = false);
        }
    }

    [RelayCommand]
    private async Task StartNewSessionAsync()
    {
        try
        {
            await _sessionService.CreateNewSessionAsync();
            _navigationService.Navigate(typeof(TranslationAssistant.Views.Pages.LivePage));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to start new session: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ResumeSessionAsync(Guid sessionId)
    {
        try
        {
            await _sessionService.SetCurrentSessionAsync(sessionId);
            _navigationService.Navigate(typeof(TranslationAssistant.Views.Pages.LivePage));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to resume session: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadRecentSessionsAsync();
    }
}
