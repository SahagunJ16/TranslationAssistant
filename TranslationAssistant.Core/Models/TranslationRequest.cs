using System;

namespace TranslationAssistant.Core.Models;

public sealed record TranslationRequest
{
    public string OriginalText { get; init; } = string.Empty;
    public string SourceLanguage { get; init; } = string.Empty;
    public string TargetLanguage { get; init; } = string.Empty;
}
