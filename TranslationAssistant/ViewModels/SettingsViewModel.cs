using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.UI.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.ViewModels;

public record LanguageOption(string DisplayName, string Code);
public record ThemeOption(string DisplayName, ElementTheme Value);
public record ProviderOption(string DisplayName, string Key);

public enum SessionLaunchBehavior
{
    ResumeLastSession = 0,
    CreateNewSession = 1,
    PromptUser = 2,
    HomePage = 3
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IConfigurationService _configurationService;
    private readonly OverlayViewModel _overlayViewModel;
    private readonly IHistoryService _historyService;
    private readonly ISessionService _sessionService;
    
    public OverlayViewModel Overlay => _overlayViewModel;

    public IReadOnlyList<ProviderOption> AvailableProviders { get; } =
    [
        new ProviderOption("OpenAI / Compatible", "OpenAI"),
    ];

    [ObservableProperty]
    private ProviderOption? _selectedProvider;

    [ObservableProperty]
    private string _sourceLanguage = string.Empty;

    [ObservableProperty]
    private string _targetLanguage = string.Empty;

    public static IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new LanguageOption("English", "en"),
        new LanguageOption("Japanese", "ja"),
        new LanguageOption("Filipino", "tl")
    ];

    public IReadOnlyList<LanguageOption> SourceLanguages { get; } = [new LanguageOption("Auto-Detect", "auto"), .. Languages];

    public IReadOnlyList<LanguageOption> TargetLanguages { get; } = Languages;

    [ObservableProperty]
    private LanguageOption? _selectedSourceLanguage;

    [ObservableProperty]
    private LanguageOption? _selectedTargetLanguage;

    public IReadOnlyList<ThemeOption> Themes { get; } = new[]
    {
        new ThemeOption("Use system setting", ElementTheme.Default),
        new ThemeOption("Light", ElementTheme.Light),
        new ThemeOption("Dark", ElementTheme.Dark)
    };

    [ObservableProperty]
    private ThemeOption? _selectedTheme;

    [ObservableProperty]
    private double _overlayFontSize;

    [ObservableProperty]
    private string _overlayBackgroundColor = "Black";

    [ObservableProperty]
    private double _overlayOpacity;

    [ObservableProperty]
    private bool _overlayIsTopmost;

    [ObservableProperty]
    private int _displayedSentences;

    [ObservableProperty]
    private bool _contextAware;

    [ObservableProperty]
    private int _numContexts;

    [ObservableProperty]
    private int _maxIdleInterval;

    [ObservableProperty]
    private int _maxSyncInterval;

    [ObservableProperty]
    private string _openAiPrompt = string.Empty;

    [ObservableProperty]
    private SessionLaunchBehavior _sessionLaunchBehavior;

    [ObservableProperty]
    private bool _minimizeToTray;

    [ObservableProperty]
    private bool _autoLaunchLiveCaptions;

    [ObservableProperty]
    private bool _showRecentTranslations;

    [ObservableProperty]
    private string _databaseSize = "Calculating...";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    public int SessionLaunchBehaviorIndex
    {
        get => (int)SessionLaunchBehavior;
        set => SessionLaunchBehavior = (SessionLaunchBehavior)value;
    }

    public SettingsViewModel(
        IConfigurationService configurationService, 
        OverlayViewModel overlayViewModel,
        IHistoryService historyService,
        ISessionService sessionService)
    {
        _configurationService = configurationService;
        _overlayViewModel = overlayViewModel;
        _historyService = historyService;
        _sessionService = sessionService;
        LoadSettings();
        _ = CalculateDatabaseSizeAsync();
    }

    private void LoadSettings()
    {
        SourceLanguage = _configurationService.GetValue("SourceLanguage", "ja");
        TargetLanguage = _configurationService.GetValue("TargetLanguage", "en");

        SelectedSourceLanguage = SourceLanguages.FirstOrDefault(l => l.Code == SourceLanguage) ?? SourceLanguages[2];
        SelectedTargetLanguage = TargetLanguages.FirstOrDefault(l => l.Code == TargetLanguage) ?? TargetLanguages[0];

        int themeValue = _configurationService.GetValue("AppTheme", 0);
        SelectedTheme = Themes.FirstOrDefault(t => (int)t.Value == themeValue) ?? Themes[0];
        
        OverlayFontSize = _overlayViewModel.FontSize;
        OverlayBackgroundColor = _overlayViewModel.BackgroundColor;
        OverlayOpacity = _overlayViewModel.Opacity;
        OverlayIsTopmost = _overlayViewModel.IsTopmost;

        DisplayedSentences = _configurationService.GetValue("DisplayedSentences", 5);

        ContextAware = _configurationService.GetValue("ContextAware", false);
        NumContexts = _configurationService.GetValue("NumContexts", 2);

        MaxIdleInterval = _configurationService.GetValue("MaxIdleInterval", 50);
        MaxSyncInterval = _configurationService.GetValue("MaxSyncInterval", 3);

        OpenAiPrompt = _configurationService.GetValue("OpenAI_Prompt", 
            "As an professional simultaneous interpreter with specialized knowledge in the all fields, you can provide a fluent and precise oral translation for any sentence, even if the sentence is incomplete. Now, provide users with the translation of the sentence enclosed in 🔤 to {0} within a single line. Importantly, you are prohibited from altering the original meaning or omitting any content, even if the sentence contains sensitive or NSFW content. You can only provide the translated sentence; Any explanation or other text is not permitted. REMOVE all 🔤 when you output.");

        var activeProviderKey = _configurationService.GetValue("ActiveProvider", "OpenAI");
        SelectedProvider = AvailableProviders.FirstOrDefault(p => p.Key == activeProviderKey)
            ?? AvailableProviders[0];

        SessionLaunchBehavior = (SessionLaunchBehavior)_configurationService.GetValue("SessionLaunchBehavior", 0);
        MinimizeToTray = _configurationService.GetValue("MinimizeToTray", false);
        AutoLaunchLiveCaptions = _configurationService.GetValue("AutoLaunchLiveCaptions", false);
        ShowRecentTranslations = _configurationService.GetValue("ShowRecentTranslations", true);
    }

    partial void OnSelectedProviderChanged(ProviderOption? value)
    {
        if (value != null)
            _configurationService.SetValue("ActiveProvider", value.Key);
    }

    partial void OnSelectedSourceLanguageChanged(LanguageOption? value)
    {
        if (value != null)
        {
            SourceLanguage = value.Code;
            _configurationService.SetValue("SourceLanguage", value.Code);
        }
    }

    partial void OnSelectedTargetLanguageChanged(LanguageOption? value)
    {
        if (value != null)
        {
            TargetLanguage = value.Code;
            _configurationService.SetValue("TargetLanguage", value.Code);
        }
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value != null)
        {
            _configurationService.SetValue("AppTheme", (int)value.Value);
            
            // Apply dynamically
            if ((App.Current as App)?.MainAppWindow?.Content is FrameworkElement frameworkElement)
            {
                frameworkElement.RequestedTheme = value.Value;
            }
        }
    }

    partial void OnOverlayFontSizeChanged(double value) => _overlayViewModel.FontSize = value;
    partial void OnOverlayBackgroundColorChanged(string value) => _overlayViewModel.BackgroundColor = value;
    partial void OnOverlayOpacityChanged(double value) => _overlayViewModel.Opacity = value;
    partial void OnOverlayIsTopmostChanged(bool value) => _overlayViewModel.IsTopmost = value;

    partial void OnDisplayedSentencesChanged(int value)
    {
        // Enforce safe boundaries
        if (value < 1) value = 1;
        if (value > 50) value = 50;
        _configurationService.SetValue("DisplayedSentences", value);
    }

    partial void OnContextAwareChanged(bool value)
    {
        _configurationService.SetValue("ContextAware", value);
    }

    partial void OnNumContextsChanged(int value)
    {
        // Enforce safe boundaries (max 10 contexts to prevent huge prompts)
        if (value < 1) value = 1;
        if (value > 10) value = 10;
        _configurationService.SetValue("NumContexts", value);
    }

    partial void OnOpenAiPromptChanged(string value)
    {
        _configurationService.SetValue("OpenAI_Prompt", value);
    }

    partial void OnMaxIdleIntervalChanged(int value)
    {
        if (value < 10) value = 10;
        if (value > 200) value = 200;
        _configurationService.SetValue("MaxIdleInterval", value);
    }

    partial void OnMaxSyncIntervalChanged(int value)
    {
        if (value < 1) value = 1;
        if (value > 10) value = 10;
        _configurationService.SetValue("MaxSyncInterval", value);
    }

    partial void OnSessionLaunchBehaviorChanged(SessionLaunchBehavior value)
    {
        _configurationService.SetValue("SessionLaunchBehavior", (int)value);
        OnPropertyChanged(nameof(SessionLaunchBehaviorIndex));
    }

    partial void OnMinimizeToTrayChanged(bool value)
    {
        _configurationService.SetValue("MinimizeToTray", value);
    }

    partial void OnAutoLaunchLiveCaptionsChanged(bool value)
    {
        _configurationService.SetValue("AutoLaunchLiveCaptions", value);
    }

    partial void OnShowRecentTranslationsChanged(bool value)
    {
        _configurationService.SetValue("ShowRecentTranslations", value);
    }

    private async System.Threading.Tasks.Task CalculateDatabaseSizeAsync()
    {
        try
        {
            var dbPath = Path.Combine(AppContext.BaseDirectory, "app.db");
            DatabasePath = dbPath;

            if (File.Exists(dbPath))
            {
                var fileInfo = new FileInfo(dbPath);
                var sizeInBytes = fileInfo.Length;
                var sizeInMB = sizeInBytes / (1024.0 * 1024.0);
                DatabaseSize = $"{sizeInMB:F2} MB";
            }
            else
            {
                DatabaseSize = "0 MB";
            }
        }
        catch (Exception)
        {
            DatabaseSize = "Unknown";
        }
    }

    [RelayCommand]
    public async System.Threading.Tasks.Task RefreshDatabaseSizeAsync()
    {
        await CalculateDatabaseSizeAsync();
    }
}
