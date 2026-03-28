using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

public enum HistoryTimeRange
{
    LastHour,
    Last24Hours,
    Last7Days,
    Last4Weeks,
    CustomRange,
    AllTime
}

public class SessionListItem
{
    public Guid? Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
}

public sealed partial class HistoryViewModel : ObservableObject, IDisposable
{
    private readonly IHistoryService _historyService;
    private readonly ISessionService _sessionService;
    private readonly IDiagnosticsService _diagnostics;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;
    private bool _isPageActive;

    private int _totalCount;

    // --- Pagination ---
    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private int _totalPages = 1;

    [ObservableProperty]
    private int _pageSize = 100;

    // Handle page changes from PagerControl
    partial void OnCurrentPageChanged(int value)
    {
        _ = LoadHistoryAsync();
    }

    partial void OnPageSizeChanged(int value)
    {
        CurrentPage = 1;
        _ = LoadHistoryAsync();
    }

    // --- Filters ---
    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private Guid? _selectedSessionId;

    [ObservableProperty]
    private DateTimeOffset? _filterStartDate;

    [ObservableProperty]
    private DateTimeOffset? _filterEndDate;

    [ObservableProperty]
    private bool _isFilterPanelOpen;

    [ObservableProperty]
    private Visibility _filterPanelVisibility = Visibility.Collapsed;

    partial void OnIsFilterPanelOpenChanged(bool value)
    {
        FilterPanelVisibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public int ActiveFilterCount
    {
        get
        {
            int count = 0;
            if (!string.IsNullOrWhiteSpace(SearchText)) count++;
            if (SelectedSessionId.HasValue) count++;
            if (FilterStartDate.HasValue) count++;
            if (FilterEndDate.HasValue) count++;
            return count;
        }
    }

    public Visibility HasActiveFilters => ActiveFilterCount > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string FilterBadgeText => ActiveFilterCount > 0 ? $"({ActiveFilterCount})" : string.Empty;

    public string EmptyStateTitle => ActiveFilterCount > 0 ? "No results found" : "No translation history yet";

    public string EmptyStateMessage => ActiveFilterCount > 0 
        ? "Try adjusting your filters to see more results." 
        : "Translations will appear here as you use the app.";

    // --- State ---
    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private Visibility _showEmptyState = Visibility.Collapsed;

    [ObservableProperty]
    private Visibility _showContent = Visibility.Collapsed;

    [ObservableProperty]
    private string _resultCountText = string.Empty;

    // --- Copy notification ---
    [ObservableProperty]
    private bool _showCopyNotification;

    [ObservableProperty]
    private string _copyNotificationText = string.Empty;

    // --- Data ---
    public ObservableCollection<HistoryDateGroup> GroupedEntries { get; } = new();
    public ObservableCollection<SessionListItem> AvailableSessions { get; } = new();

    public HistoryViewModel(IHistoryService historyService, IDiagnosticsService diagnostics, ISessionService sessionService)
    {
        _historyService = historyService;
        _diagnostics = diagnostics;
        _sessionService = sessionService;
        _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        _historyService.HistoryEntryAdded += OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated += OnHistoryEntryUpdated;
    }

    // --- Page Lifecycle ---

    public void OnPageActivated() => _isPageActive = true;

    public void OnPageDeactivated() => _isPageActive = false;

    // --- Load Sessions ---

    public async Task LoadSessionsAsync()
    {
        try
        {
            var sessions = await _sessionService.GetAllSessionsAsync();
            AvailableSessions.Clear();
            AvailableSessions.Add(new SessionListItem { Id = null, DisplayName = "All Sessions" });
            
            foreach (var session in sessions)
            {
                // Only show sessions that have history entries
                if (await _sessionService.SessionHasHistoryAsync(session.Id))
                {
                    AvailableSessions.Add(new SessionListItem
                    {
                        Id = session.Id,
                        DisplayName = session.Name
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to load sessions.", ex);
        }
    }

    // --- Load / Refresh ---

    [RelayCommand]
    public async Task LoadHistoryAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            var query = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();
            var offset = (CurrentPage - 1) * PageSize;

            // Convert DateTimeOffset? to DateTime? with default times (00:00 for start, 23:59:59 for end)
            DateTime? startDate = FilterStartDate.HasValue
                ? FilterStartDate.Value.Date
                : null;
            DateTime? endDate = FilterEndDate.HasValue
                ? FilterEndDate.Value.Date.AddDays(1).AddTicks(-1)
                : null;

            _totalCount = await _historyService.GetHistoryCountAsync(
                SelectedSessionId,
                query,
                startDate,
                endDate);

            TotalPages = Math.Max(1, (int)Math.Ceiling((double)_totalCount / PageSize));

            var entries = await _historyService.SearchHistoryAsync(
                SelectedSessionId,
                query,
                startDate,
                endDate,
                offset,
                PageSize);

            GroupedEntries.Clear();
            AppendToGroups(entries);

            UpdateResultCountText();
            UpdateVisibility();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to load history.", ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateResultCountText()
    {
        if (_totalCount == 0)
        {
            ResultCountText = "No results";
        }
        else
        {
            int start = (CurrentPage - 1) * PageSize + 1;
            int end = Math.Min(CurrentPage * PageSize, _totalCount);
            ResultCountText = $"Showing {start}-{end} of {_totalCount} results";
        }
    }

    // --- Grouping helpers ---

    private void AppendToGroups(System.Collections.Generic.IReadOnlyList<HistoryEntry> entries)
    {
        foreach (var entry in entries)
        {
            var localDate = entry.Timestamp.ToLocalTime().Date;
            var label = HistoryDateGroup.GetLabel(localDate);

            var group = GroupedEntries.FirstOrDefault(g => g.Date == localDate);
            if (group == null)
            {
                group = new HistoryDateGroup(label, localDate, Enumerable.Empty<HistoryEntryViewModel>());

                // Insert in chronological DESC order (newest group first)
                int insertIndex = GroupedEntries
                    .TakeWhile(g => g.Date > localDate)
                    .Count();
                GroupedEntries.Insert(insertIndex, group);
            }

            group.Add(new HistoryEntryViewModel(entry));
        }
    }

    // --- Filter Commands ---

    [RelayCommand]
    private void ToggleFilterPanel()
    {
        IsFilterPanelOpen = !IsFilterPanelOpen;
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        SelectedSessionId = null;
        FilterStartDate = null;
        FilterEndDate = null;
        SearchText = string.Empty;
        CurrentPage = 1;
        OnPropertyChanged(nameof(ActiveFilterCount));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(FilterBadgeText));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateMessage));
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task ApplyFiltersAsync()
    {
        CurrentPage = 1;
        OnPropertyChanged(nameof(ActiveFilterCount));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(FilterBadgeText));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateMessage));
        await LoadHistoryAsync();
    }

    // --- Quick Date Filters ---

    [RelayCommand]
    private async Task SetFilterTodayAsync()
    {
        var now = DateTime.Now;
        FilterStartDate = new DateTimeOffset(now.Date);
        FilterEndDate = new DateTimeOffset(now.Date);
        await ApplyFiltersAsync();
    }

    [RelayCommand]
    private async Task SetFilterLast7DaysAsync()
    {
        var now = DateTime.Now;
        FilterStartDate = new DateTimeOffset(now.Date.AddDays(-6));
        FilterEndDate = new DateTimeOffset(now.Date);
        await ApplyFiltersAsync();
    }

    [RelayCommand]
    private async Task SetFilterLast30DaysAsync()
    {
        var now = DateTime.Now;
        FilterStartDate = new DateTimeOffset(now.Date.AddDays(-29));
        FilterEndDate = new DateTimeOffset(now.Date);
        await ApplyFiltersAsync();
    }

    [RelayCommand]
    private async Task SetFilterThisMonthAsync()
    {
        var now = DateTime.Now;
        FilterStartDate = new DateTimeOffset(new DateTime(now.Year, now.Month, 1));
        FilterEndDate = new DateTimeOffset(now.Date);
        await ApplyFiltersAsync();
    }

    // --- Clear History ---

    public async Task ClearHistoryByRangeAsync(HistoryTimeRange range, Guid? sessionId = null, DateTime? customStartUtc = null, DateTime? customEndUtc = null)
    {
        var now = DateTime.UtcNow;

        if (range == HistoryTimeRange.AllTime && !sessionId.HasValue)
        {
            await _historyService.DeleteAllAsync();
        }
        else
        {
            (DateTime? start, DateTime? end) = range switch
            {
                HistoryTimeRange.LastHour    => (now.AddHours(-1),  (DateTime?)null),
                HistoryTimeRange.Last24Hours => (now.AddHours(-24), (DateTime?)null),
                HistoryTimeRange.Last7Days   => (now.AddDays(-7),   (DateTime?)null),
                HistoryTimeRange.Last4Weeks  => (now.AddDays(-28),  (DateTime?)null),
                HistoryTimeRange.CustomRange => (customStartUtc,    customEndUtc),
                HistoryTimeRange.AllTime     => (null, null),
                _ => throw new ArgumentOutOfRangeException(nameof(range))
            };

            // If session-specific, filter by date range within that session
            if (sessionId.HasValue)
            {
                var sessionEntries = await _historyService.SearchHistoryAsync(sessionId, null, start, end, 0, int.MaxValue);
                var entryIds = sessionEntries.Select(e => e.Id).ToList();
                if (entryIds.Any())
                {
                    await _historyService.DeleteEntriesAsync(entryIds);
                }
            }
            else
            {
                await _historyService.DeleteByDateRangeAsync(start, end);
            }
        }

        await LoadHistoryAsync();
    }

    // --- Export ---

    public string GetExportFilename()
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var parts = new List<string> { "TranslationHistory" };

        if (SelectedSessionId.HasValue)
        {
            var session = AvailableSessions.FirstOrDefault(s => s.Id == SelectedSessionId.Value);
            if (session != null)
            {
                var sessionName = session.DisplayName.Replace(" ", "_").Replace("-", "");
                parts.Add(sessionName);
            }
        }

        if (FilterStartDate.HasValue && FilterEndDate.HasValue)
        {
            parts.Add($"{FilterStartDate.Value:yyyyMMdd}-{FilterEndDate.Value:yyyyMMdd}");
        }
        else if (FilterStartDate.HasValue)
        {
            parts.Add($"From{FilterStartDate.Value:yyyyMMdd}");
        }
        else if (FilterEndDate.HasValue)
        {
            parts.Add($"Until{FilterEndDate.Value:yyyyMMdd}");
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            parts.Add("Filtered");
        }

        parts.Add(timestamp);

        return string.Join("_", parts) + ".csv";
    }

    public string GetExportFilterInfo()
    {
        var lines = new List<string>();

        if (SelectedSessionId.HasValue)
        {
            var session = AvailableSessions.FirstOrDefault(s => s.Id == SelectedSessionId.Value);
            if (session != null)
            {
                lines.Add($"Session: {session.DisplayName}");
            }
        }

        if (FilterStartDate.HasValue)
        {
            lines.Add($"Start Date: {FilterStartDate.Value:yyyy-MM-dd} (00:00:00)");
        }

        if (FilterEndDate.HasValue)
        {
            lines.Add($"End Date: {FilterEndDate.Value:yyyy-MM-dd} (23:59:59)");
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            lines.Add($"Search: {SearchText}");
        }

        lines.Add($"Total Results: {_totalCount}");
        lines.Add($"Exported: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        return lines.Count > 1 ? string.Join("\n", lines) + "\n\n" : string.Empty;
    }

    public async Task ExportToStreamAsync(Stream outputStream)
    {
        // Get current filtered results
        var allFilteredEntries = await _historyService.SearchHistoryAsync(
            SelectedSessionId,
            string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
            FilterStartDate.HasValue ? FilterStartDate.Value.Date : null,
            FilterEndDate.HasValue ? FilterEndDate.Value.Date.AddDays(1).AddTicks(-1) : null,
            0,
            int.MaxValue);

        // Write filter info as CSV comments
        using var writer = new StreamWriter(outputStream, System.Text.Encoding.UTF8, leaveOpen: true);
        var filterInfo = GetExportFilterInfo();
        if (!string.IsNullOrEmpty(filterInfo))
        {
            foreach (var line in filterInfo.Split('\n'))
            {
                if (!string.IsNullOrEmpty(line))
                {
                    await writer.WriteLineAsync($"# {line}");
                }
            }
        }

        // Write CSV header
        await writer.WriteLineAsync("Timestamp,SessionName,OriginalText,TranslatedText,TargetLanguage,Provider");

        // Write entries
        foreach (var entry in allFilteredEntries.OrderBy(e => e.Timestamp))
        {
            var sessionName = entry.Session?.Name ?? "Unknown";
            var csvLine = $"\"{entry.Timestamp:yyyy-MM-dd HH:mm:ss}\",\"{EscapeCsv(sessionName)}\",\"{EscapeCsv(entry.OriginalText)}\",\"{EscapeCsv(entry.TranslatedText)}\",\"{entry.TargetLanguage}\",\"{entry.ApiName}\"";
            await writer.WriteLineAsync(csvLine);
        }

        await writer.FlushAsync();
    }

    private string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.Replace("\"", "\"\"");
    }

    // --- Copy ---

    [RelayCommand]
    private void CopyText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
        dataPackage.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);

        ShowCopyNotification = false;
        CopyNotificationText = "Copied to clipboard";
        ShowCopyNotification = true;

        _dispatcherQueue?.TryEnqueue(async () =>
        {
            await Task.Delay(1500);
            ShowCopyNotification = false;
        });
    }

    // --- Live Update: New Entry ---

    private void OnHistoryEntryAdded(object? sender, HistoryEntry entry)
    {
        if (!_isPageActive) return;

        void UpdateAction()
        {
            bool hasFilters = !string.IsNullOrWhiteSpace(SearchText) 
                || SelectedSessionId.HasValue 
                || FilterStartDate.HasValue 
                || FilterEndDate.HasValue;
            if (hasFilters) return;

            // Only add to UI if we're on page 1
            if (CurrentPage != 1) return;

            var localDate = entry.Timestamp.ToLocalTime().Date;
            var label = HistoryDateGroup.GetLabel(localDate);

            var group = GroupedEntries.FirstOrDefault(g => g.Date == localDate);
            if (group == null)
            {
                group = new HistoryDateGroup(label, localDate, Enumerable.Empty<HistoryEntryViewModel>());
                GroupedEntries.Insert(0, group);
            }

            group.Insert(0, new HistoryEntryViewModel(entry));
            _totalCount++;

            UpdateVisibility();
        }

        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
            _dispatcherQueue.TryEnqueue(UpdateAction);
        else
            UpdateAction();
    }

    // --- Live Update: In-Place Update ---

    private void OnHistoryEntryUpdated(object? sender, HistoryEntry updatedEntry)
    {
        if (!_isPageActive) return;

        void UpdateAction()
        {
            foreach (var group in GroupedEntries)
            {
                var existing = group.FirstOrDefault(e => e.Entry.Id == updatedEntry.Id);
                if (existing != null)
                {
                    existing.UpdateFrom(updatedEntry);
                    return;
                }
            }
        }

        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
            _dispatcherQueue.TryEnqueue(UpdateAction);
        else
            UpdateAction();
    }

    // --- Visibility ---

    private void UpdateVisibility()
    {
        bool hasEntries = GroupedEntries.Any(g => g.Count > 0);
        ShowContent = hasEntries ? Visibility.Visible : Visibility.Collapsed;
        ShowEmptyState = hasEntries ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Dispose()
    {
        _historyService.HistoryEntryAdded -= OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated -= OnHistoryEntryUpdated;
    }
}
