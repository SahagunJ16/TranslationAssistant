using System;

namespace TranslationAssistant.Core.Models;

public sealed record CaptionGeneratedMessage
{
    public string Text { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
}
