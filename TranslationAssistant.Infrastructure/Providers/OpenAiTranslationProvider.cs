using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Interfaces;
using TranslationAssistant.Core.Models;
using TranslationAssistant.Core.Results;

namespace TranslationAssistant.Infrastructure.Providers;

public sealed class OpenAiTranslationProvider : ITranslationProvider
{
    private readonly IConfigurationService _configurationService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly HttpClient _httpClient;

    public string ProviderKey => "OpenAI";

    public OpenAiTranslationProvider(IConfigurationService configurationService, IDiagnosticsService diagnosticsService)
    {
        _configurationService = configurationService;
        _diagnosticsService = diagnosticsService;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        var apiKey = _configurationService.GetProviderApiKey(ProviderKey);
        var apiUrl = _configurationService.GetValue($"{ProviderKey}_ApiUrl", "https://api.openai.com/v1/chat/completions");
        var modelName = _configurationService.GetValue($"{ProviderKey}_Model", "gpt-3.5-turbo");
        var temperature = _configurationService.GetValue($"{ProviderKey}_Temperature", 0.0);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return TranslationResult.Failure("API key is missing in configuration.");
        }

        var defaultPrompt = "As an professional simultaneous interpreter with specialized knowledge in the all fields, you can provide a fluent and precise oral translation for any sentence, even if the sentence is incomplete. Now, provide users with the translation of the sentence enclosed in 🔤 to {0} within a single line. Importantly, you are prohibited from altering the original meaning or omitting any content, even if the sentence contains sensitive or NSFW content. You can only provide the translated sentence; Any explanation or other text is not permitted. REMOVE all 🔤 when you output.";
        var storedPrompt = _configurationService.GetValue($"{ProviderKey}_Prompt", defaultPrompt);
        if (string.IsNullOrWhiteSpace(storedPrompt)) storedPrompt = defaultPrompt;

        var systemPrompt = string.Format(storedPrompt, request.TargetLanguage);

        var messagesList = new System.Collections.Generic.List<object>
        {
            new { role = "system", content = systemPrompt }
        };

        if (request.ContextEntries != null)
        {
            foreach (var entry in request.ContextEntries)
            {
                var safeReply = System.Text.RegularExpressions.Regex.Replace(entry.TranslatedText, @"^\[.*?\]\s*", "");
                messagesList.Add(new { role = "user", content = $"🔤 {entry.OriginalText} 🔤" });
                messagesList.Add(new { role = "assistant", content = safeReply });
            }
        }

        messagesList.Add(new { role = "user", content = $"🔤 {request.OriginalText} 🔤" });

        var payload = new
        {
            model = modelName,
            temperature = temperature,
            messages = messagesList.ToArray()
        };

        var jsonOptions = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
        var jsonContent = JsonSerializer.Serialize(payload, jsonOptions);
        using var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var response = await _httpClient.PostAsync(apiUrl, content, cancellationToken);
            stopwatch.Stop();

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _diagnosticsService.LogWarning($"OpenAI provider returned HTTP {response.StatusCode}: {errorContent}");
                return TranslationResult.Failure($"HTTP Error {response.StatusCode}");
            }

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            using var jsonDoc = JsonDocument.Parse(responseBody);
            
            if (jsonDoc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var message = choices[0].GetProperty("message");
                var translatedText = message.GetProperty("content").GetString()?.Trim();

                if (string.IsNullOrEmpty(translatedText))
                {
                    return TranslationResult.Failure("Received empty content from OpenAI.");
                }

                translatedText = System.Text.RegularExpressions.Regex.Replace(
                    translatedText, 
                    @"<think>.*?</think>", 
                    "", 
                    System.Text.RegularExpressions.RegexOptions.Singleline).Trim();

                return TranslationResult.Success(translatedText, stopwatch.Elapsed);
            }
            
            return TranslationResult.Failure("Unexpected JSON response format from OpenAI.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();
            _diagnosticsService.LogInformation("OpenAI translation request was canceled by the pipeline.");
            throw; // Propagate cancellation up
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _diagnosticsService.LogError("Exception during OpenAI translation API call", ex);
            return TranslationResult.Failure($"Exception: {ex.Message}");
        }
    }

    public Task ValidateConfigurationAsync()
    {
        var apiKey = _configurationService.GetProviderApiKey(ProviderKey);
        var apiUrl = _configurationService.GetValue($"{ProviderKey}_ApiUrl", "");
        var model = _configurationService.GetValue($"{ProviderKey}_Model", "");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException($"API key for {ProviderKey} provider is not configured.");
        }

        if (string.IsNullOrWhiteSpace(apiUrl) || !Uri.TryCreate(apiUrl, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException($"API URL for {ProviderKey} is missing or invalid.");
        }

        if (string.IsNullOrWhiteSpace(model))
        {
            throw new InvalidOperationException($"Model for {ProviderKey} is not configured.");
        }

        return Task.CompletedTask;
    }
}
