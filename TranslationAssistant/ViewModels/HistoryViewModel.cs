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

public sealed partial class HistoryViewModel : ObservableObject, IDisposable
{
    private readonly IHistoryService _historyService;
    private readonly IDiagnosticsService _diagnostics;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;
    private bool _isPageActive; // tracks whether the History page is currently visible

    // --- Pagination ---
    private static readonly int[] AvailablePageSizes = [20, 50, 100];
    public IReadOnlyList<int> PageSizeOptions => AvailablePageSizes;

    [ObservableProperty]
    private int _pageSize = 20;

    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _totalPages = 1;

    // --- Filters ---
    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? _startDate;

    [ObservableProperty]
    private DateTimeOffset? _endDate;

    // --- State ---
    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private Visibility _showEmptyState = Visibility.Collapsed;

    [ObservableProperty]
    private Visibility _showContent = Visibility.Collapsed;

    // --- Copy notification ---
    [ObservableProperty]
    private bool _showCopyNotification;

    [ObservableProperty]
    private string _copyNotificationText = string.Empty;

    // --- Data ---
    public ObservableCollection<SelectableHistoryEntry> HistoryEntries { get; } = new();

    public HistoryViewModel(IHistoryService historyService, IDiagnosticsService diagnostics)
    {
        _historyService = historyService;
        _diagnostics = diagnostics;
        _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        _historyService.HistoryEntryAdded += OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated += OnHistoryEntryUpdated;
    }

    // --- Page Lifecycle ---

    public void OnPageActivated()
    {
        _isPageActive = true;
    }

    public void OnPageDeactivated()
    {
        _isPageActive = false;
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
            DateTime? start = StartDate?.UtcDateTime;
            DateTime? end = EndDate?.UtcDateTime.Date.AddDays(1).AddTicks(-1); // end of day

            TotalCount = await _historyService.GetHistoryCountAsync(query, start, end);
            TotalPages = Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));

            if (CurrentPage > TotalPages) CurrentPage = TotalPages;

            int skip = (CurrentPage - 1) * PageSize;
            var entries = await _historyService.SearchHistoryAsync(query, start, end, skip, PageSize);

            HistoryEntries.Clear();
            foreach (var entry in entries)
            {
                HistoryEntries.Add(new SelectableHistoryEntry(entry));
            }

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

    // --- Pagination Commands ---

    [RelayCommand]
    private async Task GoToPreviousPageAsync()
    {
        if (CurrentPage > 1)
        {
            CurrentPage--;
            await LoadHistoryAsync();
        }
    }

    [RelayCommand]
    private async Task GoToNextPageAsync()
    {
        if (CurrentPage < TotalPages)
        {
            CurrentPage++;
            await LoadHistoryAsync();
        }
    }

    partial void OnPageSizeChanged(int value)
    {
        CurrentPage = 1;
        _ = LoadHistoryAsync();
    }

    // --- Filter Commands ---

    [RelayCommand]
    private async Task ApplyFiltersAsync()
    {
        CurrentPage = 1;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = string.Empty;
        StartDate = null;
        EndDate = null;
        CurrentPage = 1;
        _ = LoadHistoryAsync();
    }

    // --- Selection ---

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in HistoryEntries)
        {
            item.IsSelected = true;
        }
    }

    [RelayCommand]
    private void DeselectAll()
    {
        foreach (var item in HistoryEntries)
        {
            item.IsSelected = false;
        }
    }

    public int SelectedCount => HistoryEntries.Count(e => e.IsSelected);

    public IReadOnlyList<Guid> GetSelectedIds()
    {
        return HistoryEntries
            .Where(e => e.IsSelected)
            .Select(e => e.Entry.Id)
            .ToList();
    }

    // --- Batch Delete ---

    [RelayCommand]
    public async Task DeleteSelectedAsync()
    {
        var selectedIds = GetSelectedIds();
        if (selectedIds.Count > 0)
        {
            await _historyService.DeleteEntriesAsync(selectedIds);
        }
        else
        {
            await _historyService.DeleteAllAsync();
        }
        await LoadHistoryAsync();
    }

    // --- Export ---

    public async Task ExportToStreamAsync(Stream outputStream)
    {
        var selectedIds = GetSelectedIds();
        if (selectedIds.Count > 0)
        {
            await _historyService.ExportCsvAsync(selectedIds, outputStream);
        }
        else
        {
            await _historyService.ExportCsvAsync(null, outputStream);
        }
    }

    // --- Copy ---

    [RelayCommand]
    private void CopyText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
        dataPackage.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);

        // Show brief notification
        ShowCopyNotification = false; // reset first to re-trigger animation
        CopyNotificationText = "Copied to clipboard";
        ShowCopyNotification = true;

        // Auto-hide after 1.5s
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
            TotalCount++;
            TotalPages = Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));

            bool hasFilters = !string.IsNullOrWhiteSpace(SearchText) || StartDate.HasValue || EndDate.HasValue;
            if (CurrentPage == 1 && !hasFilters)
            {
                HistoryEntries.Insert(0, new SelectableHistoryEntry(entry));

                while (HistoryEntries.Count > PageSize)
                {
                    HistoryEntries.RemoveAt(HistoryEntries.Count - 1);
                }

                UpdateVisibility();
            }
        }

        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(UpdateAction);
        }
        else
        {
            UpdateAction();
        }
    }

    // --- Live Update: In-Place Update ---

    private void OnHistoryEntryUpdated(object? sender, HistoryEntry updatedEntry)
    {
        if (!_isPageActive) return;

        void UpdateAction()
        {
            var existing = HistoryEntries.FirstOrDefault(e => e.Entry.Id == updatedEntry.Id);
            if (existing != null)
            {
                existing.UpdateFrom(updatedEntry);
            }
        }

        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(UpdateAction);
        }
        else
        {
            UpdateAction();
        }
    }

    // --- Visibility ---

    private void UpdateVisibility()
    {
        bool hasEntries = HistoryEntries.Count > 0;
        ShowContent = hasEntries ? Visibility.Visible : Visibility.Collapsed;
        ShowEmptyState = hasEntries ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Dispose()
    {
        _historyService.HistoryEntryAdded -= OnHistoryEntryAdded;
        _historyService.HistoryEntryUpdated -= OnHistoryEntryUpdated;
    }
}
