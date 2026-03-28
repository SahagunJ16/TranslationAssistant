using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Pages.Settings;

public sealed partial class OverlaySettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public OverlaySettingsPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(SettingsViewModel)) as SettingsViewModel
            ?? throw new System.InvalidOperationException("SettingsViewModel not found in DI Container.");

        this.InitializeComponent();
    }
}
