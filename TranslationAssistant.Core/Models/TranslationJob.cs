using System;
using TranslationAssistant.Core.Enums;

namespace TranslationAssistant.Core.Models;

public sealed record TranslationJob
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string OriginalText { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public JobStatus Status { get; init; } = JobStatus.Pending;
}
