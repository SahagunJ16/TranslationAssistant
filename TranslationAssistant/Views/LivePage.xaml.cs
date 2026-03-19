using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views;

public sealed partial class LivePage : Page
{
    public LiveViewModel ViewModel { get; }
    private MainWindow? _mainWindow;

    public LivePage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(LiveViewModel)) as LiveViewModel 
            ?? throw new System.InvalidOperationException("LiveViewModel not found in DI Container.");
            
        this.InitializeComponent();
        this.Loaded += Page_Loaded;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        _mainWindow = (App.Current as App)?.MainAppWindow as MainWindow;
        if (_mainWindow != null)
        {
            // Sync initial state
            var vis = _mainWindow.LogCardsVisible ? Visibility.Visible : Visibility.Collapsed;
            LogCardsItemsControl.Visibility = vis;

            _mainWindow.LogCardsVisibilityChanged += OnLogCardsVisibilityChanged;
        }
    }

    private void OnLogCardsVisibilityChanged(object? sender, bool visible)
    {
        var vis = visible ? Visibility.Visible : Visibility.Collapsed;
        LogCardsItemsControl.Visibility = vis;
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_mainWindow != null)
        {
            _mainWindow.LogCardsVisibilityChanged -= OnLogCardsVisibilityChanged;
        }
        ViewModel.Dispose();
    }

    public static Visibility BoolToVis(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility InverseBoolToVis(bool value) => value ? Visibility.Collapsed : Visibility.Visible;
}
