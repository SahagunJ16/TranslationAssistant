using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// A date-keyed group of history entries for use with a grouped CollectionViewSource.
/// Extends ObservableCollection so live entries can be inserted into the group directly.
/// </summary>
public sealed class HistoryDateGroup : ObservableCollection<HistoryEntryViewModel>
{
    public string Key { get; }
    public DateTime Date { get; }

    public HistoryDateGroup(string key, DateTime date, IEnumerable<HistoryEntryViewModel> items)
        : base(items)
    {
        Key = key;
        Date = date;
    }

    /// <summary>
    /// Computes the display label for a given local date.
    /// </summary>
    public static string GetLabel(DateTime localDate)
    {
        var today = DateTime.Today;
        if (localDate.Date == today) return "Today";
        if (localDate.Date == today.AddDays(-1)) return "Yesterday";
        if (localDate.Year == today.Year) return localDate.ToString("MMMM d");
        return localDate.ToString("MMMM d, yyyy");
    }
}
