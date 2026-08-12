using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Interfaces;

namespace TranslationAssistant.ViewModels;

public sealed partial class ProvidersViewModel : ObservableObject
{
    private readonly IConfigurationService _configurationService;
    private readonly IEnumerable<ITranslationProvider> _providers;
    private readonly IDiagnosticsService _diagnostics;

    public string ActiveProvider => "OpenAI";

    [ObservableProperty]
    private string _openAiApiKey = string.Empty;

    [ObservableProperty]
    private string _openAiApiUrl = string.Empty;

    [ObservableProperty]
    private string _openAiModel = string.Empty;

    [ObservableProperty]
    private string _openAiPrompt = string.Empty;

    [ObservableProperty]
    private bool _isTestingConnection;

    [ObservableProperty]
    private string _testConnectionResult = string.Empty;

    [ObservableProperty]
    private bool _isTestSuccessful;

    [ObservableProperty]
    private bool _hasTestedConnection;

    public InfoBarSeverity TestConnectionSeverity =>
        IsTestSuccessful ? InfoBarSeverity.Success : InfoBarSeverity.Error;

    public ProvidersViewModel(
        IConfigurationService configurationService, 
        IEnumerable<ITranslationProvider> providers,
        IDiagnosticsService diagnostics)
    {
        _configurationService = configurationService;
        _providers = providers;
        _diagnostics = diagnostics;
        LoadSettings();
    }

    private void LoadSettings()
    {
        OpenAiApiKey = _configurationService.GetProviderApiKey("OpenAI");
        OpenAiApiUrl = _configurationService.GetValue("OpenAI_ApiUrl", "https://api.openai.com/v1/chat/completions");
        OpenAiModel = _configurationService.GetValue("OpenAI_Model", "gpt-3.5-turbo");
        OpenAiPrompt = _configurationService.GetValue("OpenAI_Prompt", 
            "As an professional simultaneous interpreter with specialized knowledge in the all fields, you can provide a fluent and precise oral translation for any sentence, even if the sentence is incomplete. Now, provide users with the translation of the sentence enclosed in 🔤 to {0} within a single line. Importantly, you are prohibited from altering the original meaning or omitting any content, even if the sentence contains sensitive or NSFW content. You can only provide the translated sentence; Any explanation or other text is not permitted. REMOVE all 🔤 when you output.");
    }

    partial void OnOpenAiApiKeyChanged(string value)
    {
        _configurationService.SetProviderApiKey("OpenAI", value);
        ResetTestState();
    }

    partial void OnOpenAiApiUrlChanged(string value)
    {
        _configurationService.SetValue("OpenAI_ApiUrl", value);
        ResetTestState();
    }

    partial void OnOpenAiModelChanged(string value)
    {
        _configurationService.SetValue("OpenAI_Model", value);
        ResetTestState();
    }

    partial void OnOpenAiPromptChanged(string value)
    {
        _configurationService.SetValue("OpenAI_Prompt", value);
    }
    
    partial void OnIsTestSuccessfulChanged(bool value) =>
        OnPropertyChanged(nameof(TestConnectionSeverity));

    private void ResetTestState()
    {
        HasTestedConnection = false;
        TestConnectionResult = string.Empty;
    }

    [RelayCommand]
    public async Task TestConnectionAsync()
    {
        if (IsTestingConnection) return;

        IsTestingConnection = true;
        HasTestedConnection = false;
        TestConnectionResult = "Testing connection...";
        
        try
        {
            var provider = _providers.FirstOrDefault(p => p.ProviderKey == "OpenAI");
            if (provider == null)
            {
                TestConnectionResult = "OpenAI provider not found in DI.";
                IsTestSuccessful = false;
                return;
            }

            // A simple validation: try to submit a tiny translation request
            // If it succeeds or returns a specific API error we can catch, we know the key works.
            
            var request = new TranslationAssistant.Core.Models.TranslationRequest
            {
                OriginalText = "Hello",
                SourceLanguage = "en",
                TargetLanguage = "es"
            };

            var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
            var result = await provider.TranslateAsync(request, cts.Token);

            HasTestedConnection = true;

            if (result.IsSuccess)
            {
                TestConnectionResult = "Connection successful!";
                IsTestSuccessful = true;
                _diagnostics.LogInformation("OpenAI test connection successful.");
            }
            else
            {
                TestConnectionResult = $"Connection failed: {result.ErrorMessage}";
                IsTestSuccessful = false;
                _diagnostics.LogWarning($"OpenAI test connection failed: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            HasTestedConnection = true;
            IsTestSuccessful = false;
            TestConnectionResult = $"Exception: {ex.Message}";
            _diagnostics.LogError("Exception during Test Connection", ex);
        }
        finally
        {
            IsTestingConnection = false;
        }
    }
}
