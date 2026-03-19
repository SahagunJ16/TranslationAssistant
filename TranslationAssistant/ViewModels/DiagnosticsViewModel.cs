using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.UI.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TranslationAssistant.Application.Abstractions;
using Windows.ApplicationModel.DataTransfer;

namespace TranslationAssistant.ViewModels;

public sealed partial class DiagnosticsViewModel : ObservableObject, IDisposable
{
    private readonly IDiagnosticsService _diagnostics;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;

    private readonly List<string> _allLogs = new();

    [ObservableProperty]
    private string _formattedLogs = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? _filterDate;

    [ObservableProperty]
    private Visibility _hasLogs = Visibility.Collapsed;

    [ObservableProperty]
    private Visibility _showEmptyState = Visibility.Visible;

    public DiagnosticsViewModel(IDiagnosticsService diagnostics)
    {
        _diagnostics = diagnostics;
        _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _diagnostics.LogAdded += OnLogAdded;
    }

    [RelayCommand]
    public void LoadLogs()
    {
        _allLogs.Clear();
        foreach (var log in _diagnostics.GetLogs())
        {
            _allLogs.Add(log);
        }
        ApplyFilterAndFormat();
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _diagnostics.ClearLogs();
        _allLogs.Clear();
        FormattedLogs = string.Empty;
        FilterDate = null;
        UpdateVisibility();
    }

    [RelayCommand]
    private void CopyLogs()
    {
        if (string.IsNullOrWhiteSpace(FormattedLogs)) return;

        var dataPackage = new DataPackage();
        dataPackage.SetText(FormattedLogs);
        Clipboard.SetContent(dataPackage);
    }

    partial void OnFilterDateChanged(DateTimeOffset? value)
    {
        ApplyFilterAndFormat();
    }

    private void ApplyFilterAndFormat()
    {
        IEnumerable<string> filtered = _allLogs;

        if (FilterDate.HasValue)
        {
            var dateStr = FilterDate.Value.ToString("yyyy-MM-dd");
            // Basic matching of the date segment inside the log string
            filtered = _allLogs.Where(log => log.Contains($" {dateStr}"));
        }

        var sb = new StringBuilder();
        foreach (var log in filtered)
        {
            sb.AppendLine(log);
        }

        FormattedLogs = sb.ToString();
        UpdateVisibility(filtered.Any());
    }

    private void OnLogAdded(object? sender, string log)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                _allLogs.Add(log);
                
                // If the log matches the filter (or no filter), append to string immediately to avoid full rebuild
                if (!FilterDate.HasValue || log.Contains($" {FilterDate.Value.ToString("yyyy-MM-dd")}"))
                {
                    FormattedLogs += log + Environment.NewLine;
                    UpdateVisibility(true);
                }
            });
        }
        else
        {
            _allLogs.Add(log);
            if (!FilterDate.HasValue || log.Contains($" {FilterDate.Value.ToString("yyyy-MM-dd")}"))
            {
                FormattedLogs += log + Environment.NewLine;
                UpdateVisibility(true);
            }
        }
    }

    private void UpdateVisibility(bool hasItems = false)
    {
        if (!hasItems)
        {
            // fallback check
            hasItems = !string.IsNullOrWhiteSpace(FormattedLogs);
        }
        HasLogs = hasItems ? Visibility.Visible : Visibility.Collapsed;
        ShowEmptyState = hasItems ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Dispose()
    {
        _diagnostics.LogAdded -= OnLogAdded;
    }
}
