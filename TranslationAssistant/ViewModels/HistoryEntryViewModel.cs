using CommunityToolkit.Mvvm.ComponentModel;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// Wrapper around HistoryEntry that exposes observable display properties and supports
/// in-place text updates when the pipeline upserts an existing entry.
/// </summary>
public sealed partial class HistoryEntryViewModel : ObservableObject
{
    public HistoryEntry Entry { get; }

    [ObservableProperty]
    private string _originalText;

    [ObservableProperty]
    private string _translatedText;

    [ObservableProperty]
    private string _formattedTimestamp;

    public HistoryEntryViewModel(HistoryEntry entry)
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
    /// Updates display properties from a modified HistoryEntry (for in-place upsert updates).
    /// </summary>
    public void UpdateFrom(HistoryEntry updated)
    {
        OriginalText = updated.OriginalText;
        TranslatedText = updated.TranslatedText;
        FormattedTimestamp = updated.Timestamp.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
    }
}
