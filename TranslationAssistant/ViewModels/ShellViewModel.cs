using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// ViewModel for the main shell window.
/// Exposes language pair display names for the title bar, sourced from the shared SettingsViewModel.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly SettingsViewModel _settings;
    private readonly ISessionService _sessionService;

    public ShellViewModel(SettingsViewModel settings, ISessionService sessionService)
    {
        _settings = settings;
        _sessionService = sessionService;
        _settings.PropertyChanged += OnSettingsPropertyChanged;
        _sessionService.CurrentSessionChanged += OnSessionChanged;
    }

    public string SourceLanguageDisplayName =>
        _settings.SelectedSourceLanguage?.DisplayName ?? "Auto-Detect";

    public string TargetLanguageDisplayName =>
        _settings.SelectedTargetLanguage?.DisplayName ?? "English";

    public bool HasActiveSession => _sessionService.CurrentSessionId.HasValue;

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.SelectedSourceLanguage))
            OnPropertyChanged(nameof(SourceLanguageDisplayName));
        else if (e.PropertyName is nameof(SettingsViewModel.SelectedTargetLanguage))
            OnPropertyChanged(nameof(TargetLanguageDisplayName));
    }

    private void OnSessionChanged(object? sender, Core.Models.Session session)
    {
        OnPropertyChanged(nameof(HasActiveSession));
    }
}
