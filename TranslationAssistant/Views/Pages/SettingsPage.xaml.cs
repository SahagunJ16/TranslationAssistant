using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.ViewModels;
using TranslationAssistant.Views.Controls.Settings;

namespace TranslationAssistant.Views.Pages;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    private readonly INavigationService _navigationService;
    private readonly IHistoryService _historyService;
    private readonly ISessionService _sessionService;

    public SettingsPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(SettingsViewModel)) as SettingsViewModel
            ?? throw new System.InvalidOperationException("SettingsViewModel not found in DI Container.");

        _navigationService = (App.Current as App)!.Host.Services.GetService(typeof(INavigationService)) as INavigationService
            ?? throw new System.InvalidOperationException("INavigationService not found in DI Container.");
        
        _historyService = (App.Current as App)!.Host.Services.GetService(typeof(IHistoryService)) as IHistoryService
            ?? throw new System.InvalidOperationException("IHistoryService not found in DI Container.");

        _sessionService = (App.Current as App)!.Host.Services.GetService(typeof(ISessionService)) as ISessionService
            ?? throw new System.InvalidOperationException("ISessionService not found in DI Container.");

        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is string section && section == "Translation")
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low,
                () => TranslationSection.StartBringIntoView());
        }
    }

    private void ProvidersCard_Click(object sender, RoutedEventArgs e)
    {
        _navigationService.Navigate(typeof(ProvidersPage), NavigationModes.DrillIn);
    }

    private void OverlayCard_Click(object sender, RoutedEventArgs e)
    {
        _navigationService.Navigate(typeof(Settings.OverlaySettingsPage), NavigationModes.DrillIn);
    }

    private async void ClearHistoryCard_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "Clear Translation History",
            PrimaryButtonText = "Clear",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot
        };

        var clearHistoryDialog = new ClearHistoryDialog();
        await clearHistoryDialog.LoadSessionsAsync(_sessionService);
        dialog.Content = clearHistoryDialog;

        var result = await dialog.ShowAsync();

        if (result == ContentDialogResult.Primary)
        {
            var sessionId = clearHistoryDialog.SelectedSessionId;
            await _historyService.DeleteHistoryBySessionAsync(sessionId);
            
            // Refresh database size
            await ViewModel.RefreshDatabaseSizeAsync();
            
            // Show success message
            var successDialog = new ContentDialog
            {
                Title = "Success",
                Content = sessionId == null 
                    ? "All translation history has been cleared."
                    : "Translation history for the selected session has been cleared.",
                CloseButtonText = "OK",
                XamlRoot = this.XamlRoot
            };
            await successDialog.ShowAsync();
        }
    }
}
