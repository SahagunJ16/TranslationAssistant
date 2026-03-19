using System;

namespace TranslationAssistant.Application.Services;

public sealed class TextNormalizer : ITextNormalizer
{
    public string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        
        // Basic normalization: trim whitespace, collapse multiple spaces
        var normalized = input.Trim();
        normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s+", " ");
        return normalized;
    }

    public bool IsDuplicate(string currentText, string newText)
    {
        return string.Equals(Normalize(currentText), Normalize(newText), StringComparison.OrdinalIgnoreCase);
    }

    public bool IsStabilized(string currentText, string newText)
    {
        // A simple heuristic: if a sentence ends with punctuation, it might be stabilized.
        // For LiveCaptions, usually texts are partial until they suddenly completely change or end with punctuation.
        // For Phase 4, we'll return true if the text hasn't changed from current to new (duplicate implies stabilized, in a way)
        // or if it ends with punctuation.
        var text = Normalize(newText);
        if (string.IsNullOrWhiteSpace(text)) return false;

        char lastChar = text[^1];
        if (lastChar == '.' || lastChar == '?' || lastChar == '!' || lastChar == '。' || lastChar == '！' || lastChar == '？')
        {
            return true;
        }

        return false;
    }

    public bool HasEndOfSentence(string input)
    {
        var text = Normalize(input);
        if (string.IsNullOrWhiteSpace(text)) return false;

        char lastChar = text[^1];
        return lastChar == '.' || lastChar == '?' || lastChar == '!' || 
               lastChar == '。' || lastChar == '！' || lastChar == '？';
    }
}
