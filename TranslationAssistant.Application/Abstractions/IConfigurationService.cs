namespace TranslationAssistant.Application.Abstractions;

public interface IConfigurationService
{
    string GetProviderApiKey(string providerKey);
    void SetProviderApiKey(string providerKey, string apiKey);
    
    T GetValue<T>(string key, T defaultValue);
    void SetValue<T>(string key, T value);
}
