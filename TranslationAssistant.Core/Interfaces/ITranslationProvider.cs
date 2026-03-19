using System.Threading;
using System.Threading.Tasks;
using TranslationAssistant.Core.Models;
using TranslationAssistant.Core.Results;

namespace TranslationAssistant.Core.Interfaces;

public interface ITranslationProvider
{
    string ProviderKey { get; }

    Task<TranslationResult> TranslateAsync(
        TranslationRequest request,
        CancellationToken cancellationToken);

    Task ValidateConfigurationAsync();
}
