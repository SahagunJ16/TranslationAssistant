using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Pages;

public sealed partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; }

    public HomePage()
    {
        var app = App.Current as App;
        ViewModel = app?.Host.Services.GetService(typeof(HomeViewModel)) as HomeViewModel
            ?? throw new InvalidOperationException("HomeViewModel not found in DI container.");
            
        InitializeComponent();
    }

    private async void StartNewSessionButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartNewSessionCommand.ExecuteAsync(null);
    }

    private async void SessionCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is Guid sessionId)
        {
            await ViewModel.ResumeSessionCommand.ExecuteAsync(sessionId);
        }
    }

    public static Visibility BoolToVis(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility InverseBoolToVis(bool value) => value ? Visibility.Collapsed : Visibility.Visible;
    
    public static Visibility ShowEmptyState(bool isLoading, int count)
    {
        return !isLoading && count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
