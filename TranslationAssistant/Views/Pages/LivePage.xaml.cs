using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Pages;

public sealed partial class LivePage : Page
{
    public LiveViewModel ViewModel { get; }

    public LivePage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(LiveViewModel)) as LiveViewModel 
            ?? throw new System.InvalidOperationException("LiveViewModel not found in DI Container.");
            
        this.InitializeComponent();
        this.Loaded += Page_Loaded;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        // Handle "Ask Me" session launch behavior
        _ = HandleSessionPromptIfNeededAsync();
    }

    private async System.Threading.Tasks.Task HandleSessionPromptIfNeededAsync()
    {
        try
        {
            var app = (App.Current as App);
            if (app == null) return;

            var configService = app.Host.Services.GetService(typeof(TranslationAssistant.Application.Abstractions.IConfigurationService)) 
                as TranslationAssistant.Application.Abstractions.IConfigurationService;
            var sessionService = app.Host.Services.GetService(typeof(TranslationAssistant.Application.Abstractions.ISessionService)) 
                as TranslationAssistant.Application.Abstractions.ISessionService;

            if (configService == null || sessionService == null) return;

            var launchBehavior = configService.GetValue("SessionLaunchBehavior", 0);

            // Only show dialog if "Ask me" is selected AND no session is active yet
            if (launchBehavior == 2 && sessionService.CurrentSessionId == null)
            {
                var dialog = new ContentDialog
                {
                    Title = "Start Translation Session",
                    Content = "Would you like to resume your last session or start a new one?",
                    PrimaryButtonText = "Resume Last",
                    SecondaryButtonText = "Start New",
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = this.XamlRoot
                };

                var result = await dialog.ShowAsync();

                if (result == ContentDialogResult.Primary) // Resume Last
                {
                    try
                    {
                        var lastSession = await sessionService.GetLastActiveSessionAsync();
                        if (lastSession != null)
                        {
                            await sessionService.SetCurrentSessionAsync(lastSession.Id);
                        }
                        else
                        {
                            // No previous session, create new one
                            await sessionService.CreateNewSessionAsync();
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // No session to resume, create new one
                        await sessionService.CreateNewSessionAsync();
                    }
                }
                else // Start New (Secondary button)
                {
                    await sessionService.CreateNewSessionAsync();
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to handle session prompt: {ex.Message}");
        }
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private void PipelineToggle_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ToggleCaptureCommand.Execute(null);
    }

    public static Visibility BoolToVis(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility InverseBoolToVis(bool value) => value ? Visibility.Collapsed : Visibility.Visible;
    
    public static string PipelineIcon(bool isRunning) => isRunning ? "\uE71A" : "\uE768"; // Stop : Play
    public static string PipelineText(bool isRunning) => isRunning ? "Stop Translation" : "Start Translation";
}
