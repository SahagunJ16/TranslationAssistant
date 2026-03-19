using System;
using System.Threading;
using System.Threading.Tasks;
using TranslationAssistant.Core.Interfaces;
using TranslationAssistant.Core.Models;
using TranslationAssistant.Core.Results;

namespace TranslationAssistant.Infrastructure.Providers;

public sealed class DummyTranslationProvider : ITranslationProvider
{
    public string ProviderKey => "DummyProvider";

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        // Simulate network delay
        await Task.Delay(500, cancellationToken);

        // Simulated translation output
        var translated = $"[Translated ({request.TargetLanguage})]: {request.OriginalText}";
        
        return TranslationResult.Success(translated, TimeSpan.FromMilliseconds(500));
    }

    public Task ValidateConfigurationAsync()
    {
        return Task.CompletedTask;
    }
}
