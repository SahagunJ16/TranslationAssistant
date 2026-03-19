using System;

namespace TranslationAssistant.Core.Results;

public sealed record TranslationResult
{
    public bool IsSuccess { get; init; }
    public string TranslatedText { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
    public TimeSpan Duration { get; init; }
    
    public static TranslationResult Success(string text, TimeSpan duration = default) => 
        new() { IsSuccess = true, TranslatedText = text, Duration = duration };
        
    public static TranslationResult Failure(string errorMessage) => 
        new() { IsSuccess = false, ErrorMessage = errorMessage };
}
