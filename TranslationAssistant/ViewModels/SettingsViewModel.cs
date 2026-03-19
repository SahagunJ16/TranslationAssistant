using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.ViewModels;

public record LanguageOption(string DisplayName, string Code);
public record ThemeOption(string DisplayName, ElementTheme Value);

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IConfigurationService _configurationService;
    private readonly OverlayViewModel _overlayViewModel;

    // Use string array or similar for available providers in the future
    public string ActiveProvider => "OpenAI";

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
    private double _overlayOpacity;

    [ObservableProperty]
    private bool _overlayIsTopmost;

    [ObservableProperty]
    private int _displayedSentences;

    public SettingsViewModel(IConfigurationService configurationService, OverlayViewModel overlayViewModel)
    {
        _configurationService = configurationService;
        _overlayViewModel = overlayViewModel;
        LoadSettings();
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
        OverlayOpacity = _overlayViewModel.Opacity;
        OverlayIsTopmost = _overlayViewModel.IsTopmost;

        DisplayedSentences = _configurationService.GetValue("DisplayedSentences", 5);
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
    partial void OnOverlayOpacityChanged(double value) => _overlayViewModel.Opacity = value;
    partial void OnOverlayIsTopmostChanged(bool value) => _overlayViewModel.IsTopmost = value;

    partial void OnDisplayedSentencesChanged(int value)
    {
        // Enforce safe boundaries
        if (value < 1) value = 1;
        if (value > 50) value = 50;
        _configurationService.SetValue("DisplayedSentences", value);
    }
}
