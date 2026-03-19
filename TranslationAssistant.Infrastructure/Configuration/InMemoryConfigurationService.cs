using System;
using System.Collections.Concurrent;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Infrastructure.Configuration;

public sealed class InMemoryConfigurationService : IConfigurationService
{
    private readonly ConcurrentDictionary<string, string> _providerKeys = new();
    private readonly ConcurrentDictionary<string, object> _settings = new();

    public string GetProviderApiKey(string providerKey)
    {
        return _providerKeys.TryGetValue(providerKey, out var key) ? key : string.Empty;
    }

    public void SetProviderApiKey(string providerKey, string apiKey)
    {
        _providerKeys[providerKey] = apiKey;
    }

    public T GetValue<T>(string key, T defaultValue)
    {
        if (_settings.TryGetValue(key, out var value) && value is T typedValue)
        {
            return typedValue;
        }
        return defaultValue;
    }

    public void SetValue<T>(string key, T value)
    {
        if (value != null)
        {
            _settings[key] = value;
        }
    }
}
