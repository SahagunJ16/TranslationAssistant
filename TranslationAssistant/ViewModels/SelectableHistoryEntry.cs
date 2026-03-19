using System;
using CommunityToolkit.Mvvm.ComponentModel;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// Wrapper around HistoryEntry for per-item checkbox selection and in-place text updates.
/// Properties are observable so the UI updates when the entry is modified via upsert.
/// </summary>
public sealed partial class SelectableHistoryEntry : ObservableObject
{
    public HistoryEntry Entry { get; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string _originalText;

    [ObservableProperty]
    private string _translatedText;

    [ObservableProperty]
    private string _formattedTimestamp;

    public SelectableHistoryEntry(HistoryEntry entry)
    {
        Entry = entry;
        _originalText = entry.OriginalText;
        _translatedText = entry.TranslatedText;
        _formattedTimestamp = entry.Timestamp.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
    }

    public string TargetLanguageDisplayName => LanguageCodeToName(Entry.TargetLanguage);

    private static string LanguageCodeToName(string code) => code?.ToLowerInvariant() switch
    {
        "en" => "English",
        "ja" => "Japanese",
        "tl" => "Filipino",
        "ko" => "Korean",
        "zh" => "Chinese",
        "es" => "Spanish",
        "fr" => "French",
        "de" => "German",
        _ => code ?? "Unknown"
    };

    /// <summary>
    /// Update display properties from a modified HistoryEntry (for in-place upsert updates).
    /// </summary>
    public void UpdateFrom(HistoryEntry updated)
    {
        OriginalText = updated.OriginalText;
        TranslatedText = updated.TranslatedText;
        FormattedTimestamp = updated.Timestamp.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
    }
}
