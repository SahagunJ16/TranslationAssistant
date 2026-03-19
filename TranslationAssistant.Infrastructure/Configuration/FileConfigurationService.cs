using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Infrastructure.Configuration;

/// <summary>
/// A persistent JSON-file-backed configuration service.
/// Stores settings in %LOCALAPPDATA%\TranslationAssistant\settings.json.
/// Uses a ConcurrentDictionary to hold state in memory and flushes to disk on set.
/// </summary>
public sealed class FileConfigurationService : IConfigurationService
{
    private readonly string _settingsFilePath;
    private readonly ConcurrentDictionary<string, string> _providerKeys = new();
    private readonly ConcurrentDictionary<string, JsonElement> _settings = new();
    private readonly object _fileLock = new();

    public FileConfigurationService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = Path.Combine(appData, "TranslationAssistant");
        Directory.CreateDirectory(appFolder);
        _settingsFilePath = Path.Combine(appFolder, "settings.json");

        Load();
    }

    public string GetProviderApiKey(string providerKey)
    {
        return _providerKeys.TryGetValue(providerKey, out var key) ? key : string.Empty;
    }

    public void SetProviderApiKey(string providerKey, string apiKey)
    {
        _providerKeys[providerKey] = apiKey ?? string.Empty;
        Save();
    }

    public T GetValue<T>(string key, T defaultValue)
    {
        if (_settings.TryGetValue(key, out var element))
        {
            try
            {
                var value = element.Deserialize<T>();
                if (value != null) return value;
            }
            catch (JsonException)
            {
                // Fallback to default
            }
        }
        return defaultValue;
    }

    public void SetValue<T>(string key, T value)
    {
        if (value != null)
        {
            _settings[key] = JsonSerializer.SerializeToElement(value);
            Save();
        }
    }

    private void Load()
    {
        lock (_fileLock)
        {
            if (!File.Exists(_settingsFilePath)) return;

            try
            {
                var json = File.ReadAllText(_settingsFilePath);
                var doc = JsonDocument.Parse(json);
                
                if (doc.RootElement.TryGetProperty("ApiKeys", out var keysElement) && keysElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in keysElement.EnumerateObject())
                    {
                        var val = prop.Value.GetString();
                        if (val != null) _providerKeys[prop.Name] = val;
                    }
                }

                if (doc.RootElement.TryGetProperty("Settings", out var settingsElement) && settingsElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in settingsElement.EnumerateObject())
                    {
                        _settings[prop.Name] = prop.Value.Clone();
                    }
                }
            }
            catch (Exception)
            {
                // If the file is corrupt, we start fresh.
            }
        }
    }

    private void Save()
    {
        lock (_fileLock)
        {
            try
            {
                var data = new
                {
                    ApiKeys = _providerKeys,
                    Settings = _settings
                };

                var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_settingsFilePath, json);
            }
            catch (Exception)
            {
                // In a production app, we would log this failure.
            }
        }
    }
}
