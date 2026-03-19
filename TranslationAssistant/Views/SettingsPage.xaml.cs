using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(SettingsViewModel)) as SettingsViewModel 
            ?? throw new System.InvalidOperationException("SettingsViewModel not found in DI Container.");
            
        this.InitializeComponent();
    }
}
