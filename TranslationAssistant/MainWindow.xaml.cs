using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Helpers;
using TranslationAssistant.Navigation;
using TranslationAssistant.Services;
using TranslationAssistant.ViewModels;
using TranslationAssistant.Views.Pages.History;
using TranslationAssistant.Views.Pages;
using Windows.UI.Popups;

namespace TranslationAssistant
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private readonly INavigationService _navigationService;
        private readonly ITranslationPipeline _pipeline;
        private readonly IOverlayService _overlayService;
        private readonly ICaptionCaptureService _captureService;
        private readonly IHeaderService _headerService;
        private readonly INotificationService _notificationService;
        private readonly ISessionService _sessionService;
        private readonly IConfigurationService _configurationService;
        
        private readonly DispatcherTimer _toastTimer;

        private int MinWindowWidth = 800;
        private int MinWindowHeight = 600;

        private int InitialWindowWidth = 1440;
        private int InitialWindowHeight = 1080;

        public ShellViewModel ViewModel { get; }

        public IReadOnlyList<string>? Breadcrumbs => _headerService.Breadcrumbs;

        public Visibility BreadcrumbsVisibility => (Breadcrumbs == null || Breadcrumbs.Count == 0) ? Visibility.Collapsed : Visibility.Visible;

        public object? BreadcrumbsHeaderObject => (Breadcrumbs == null || Breadcrumbs.Count == 0) ? null : Breadcrumbs;

        public MainWindow(ShellViewModel viewModel, INavigationService navigationService)
        {
            ViewModel = viewModel;
            _navigationService = navigationService;

            _pipeline = (App.Current as App)!.Host.Services.GetService(typeof(ITranslationPipeline)) as ITranslationPipeline
                ?? throw new InvalidOperationException("ITranslationPipeline not found.");
            _overlayService = (App.Current as App)!.Host.Services.GetService(typeof(IOverlayService)) as IOverlayService
                ?? throw new InvalidOperationException("IOverlayService not found.");
            _captureService = (App.Current as App)!.Host.Services.GetService(typeof(ICaptionCaptureService)) as ICaptionCaptureService
                ?? throw new InvalidOperationException("ICaptionCaptureService not found.");
            _headerService = (App.Current as App)!.Host.Services.GetService(typeof(IHeaderService)) as IHeaderService
                ?? throw new InvalidOperationException("IHeaderService not found.");
            _notificationService = (App.Current as App)!.Host.Services.GetService(typeof(INotificationService)) as INotificationService
                ?? throw new InvalidOperationException("INotificationService not found.");
            _sessionService = (App.Current as App)!.Host.Services.GetService(typeof(ISessionService)) as ISessionService
                ?? throw new InvalidOperationException("ISessionService not found.");
            _configurationService = (App.Current as App)!.Host.Services.GetService(typeof(IConfigurationService)) as IConfigurationService
                ?? throw new InvalidOperationException("IConfigurationService not found.");

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (s, args) =>
            {
                GlobalToast.IsOpen = false;
                _toastTimer.Stop();
            };

            _notificationService.NotificationReceived += OnNotificationReceived;
            _headerService.HeaderChanged += HeaderService_HeaderChanged;
            _sessionService.CurrentSessionChanged += OnSessionChanged;
            _overlayService.CloseRequested += OnOverlayServiceClosed;

            InitializeComponent();
            
            RootFrame.Navigated += RootFrame_Navigated; // Subscribed to RootFrame.Navigated earlier

            ExtendsContentIntoTitleBar = true;

            var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

            if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            {
                appWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;
            }

            SetTitleBar(titleBar);
            
            if (navigationService is NavigationService navService)
            {
                navService.Initialize(RootFrame);
            }

            RootFrame.Navigated += RootFrame_Navigated;

            // Set default and minimum window size
            appWindow.Resize(new Windows.Graphics.SizeInt32(InitialWindowWidth, InitialWindowHeight));

            // Center window
            var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);
            if (displayArea != null)
            {
                var CenteredPosition = new Windows.Graphics.PointInt32(
                    ((displayArea.WorkArea.Width - InitialWindowWidth) / 2) + displayArea.WorkArea.X,
                    ((displayArea.WorkArea.Height - InitialWindowHeight) / 2) + displayArea.WorkArea.Y);
                appWindow.Move(CenteredPosition);
            }

            // Enforce minimum size via SubClassing
            _subClassDelegate = new SUBCLASSPROC(WindowSubClass);
            SetWindowSubclass(hWnd, _subClassDelegate, 0, 0);

            Closed += MainWindow_Closed;
        }

        private void UpdatePipelineButtonState()
        {
            // Pipeline button moved to Live page - no longer in title bar
            UpdateNavigationItemStates();
        }

        private void UpdateNavigationItemStates()
        {
            // Enable/disable Live Translation nav item based on active session
            NavLive.IsEnabled = _sessionService.CurrentSessionId.HasValue;
        }

        private void OnSessionChanged(object? sender, TranslationAssistant.Core.Models.Session session)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdatePipelineButtonState();
            });
        }

        private void OnOverlayServiceClosed(object? sender, EventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                TitleBarOverlayButton.IsChecked = false;
            });
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            _notificationService.NotificationReceived -= OnNotificationReceived;
            _headerService.HeaderChanged -= HeaderService_HeaderChanged;
            _sessionService.CurrentSessionChanged -= OnSessionChanged;
            _overlayService.CloseRequested -= OnOverlayServiceClosed;
            
            // Ensure all background threads and overlay windows are fully terminated
            Environment.Exit(0);
        }

        private const int WM_GETMINMAXINFO = 0x0024;
        private readonly SUBCLASSPROC _subClassDelegate;

        private delegate int SUBCLASSPROC(nint hWnd, uint uMsg, nint wParam, nint lParam, nint uIdSubclass, uint dwRefData);

        [System.Runtime.InteropServices.DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool SetWindowSubclass(nint hWnd, SUBCLASSPROC pfnSubclass, uint uIdSubclass, uint dwRefData);

        [System.Runtime.InteropServices.DllImport("comctl32.dll", SetLastError = true)]
        private static extern int DefSubclassProc(nint hWnd, uint uMsg, nint wParam, nint lParam);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        private int WindowSubClass(nint hWnd, uint uMsg, nint wParam, nint lParam, nint uIdSubclass, uint dwRefData)
        {
            if (uMsg == WM_GETMINMAXINFO)
            {
                var mmi = System.Runtime.InteropServices.Marshal.PtrToStructure<MINMAXINFO>(lParam);
                mmi.ptMinTrackSize.X = MinWindowWidth;
                mmi.ptMinTrackSize.Y = MinWindowHeight;
                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, lParam, false);
            }
            return DefSubclassProc(hWnd, uMsg, wParam, lParam);
        }

        private void AppNavigationView_Loaded(object sender, RoutedEventArgs e)
        {
            // Check if Home Page mode is enabled
            var launchBehavior = _configurationService.GetValue("SessionLaunchBehavior", 0);

            if (launchBehavior == 3) // Home Page mode
            {
                _navigationService.Navigate(typeof(HomePage));
                AppNavigationView.SelectedItem = null; // No nav item selected for Home page
            }
            else
            {
                _navigationService.Navigate(typeof(LivePage));
                AppNavigationView.SelectedItem = AppNavigationView.MenuItems[1]; // NavLive is now index 1 (Home is 0)
            }

            UpdateNavigationItemStates();
        }

        private void AppNavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (args.InvokedItemContainer.IsSelected)
                return;

            if (args.IsSettingsInvoked)
            {
                _navigationService.Navigate(typeof(SettingsPage));
            }
            else
            {
                var tag = args.InvokedItemContainer.Tag?.ToString();
                switch (tag)
                {
                    case "Home":
                        _navigationService.Navigate(typeof(HomePage));
                        break;
                    case "Live":
                        _navigationService.Navigate(typeof(LivePage));
                        break;
                    case "History":
                        _navigationService.Navigate(typeof(HistoryPage));
                        break;
                    case "Diagnostics":
                        _navigationService.Navigate(typeof(DiagnosticsPage));
                        break;
                }
            }
        }

        private void TitleBar_BackRequested(TitleBar sender, object args)
        {
            _navigationService.NavigateBack();
        }

        private void RootFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            if (e.SourcePageType == typeof(SettingsPage))
            {
                AppNavigationView.SelectedItem = AppNavigationView.SettingsItem;
            }
            else if (e.SourcePageType == typeof(HomePage))
            {
                AppNavigationView.SelectedItem = NavHome;
            }
            else if (e.SourcePageType == typeof(LivePage))
            {
                AppNavigationView.SelectedItem = NavLive;
            }
            else if (e.SourcePageType == typeof(HistoryPage))
            {
                AppNavigationView.SelectedItem = NavHistory;
            }
            else if (e.SourcePageType == typeof(ProvidersPage))
            {
                AppNavigationView.SelectedItem = AppNavigationView.SettingsItem;
            }
            else if (e.SourcePageType == typeof(DiagnosticsPage))
            {
                AppNavigationView.SelectedItem = NavDiagnostics;
            }

            if (e.Content is DependencyObject page)
            {
                var title = Shell.GetHeaderTitle(page);

                IReadOnlyList<string>? breadcrumbs = null;
                if (!string.IsNullOrWhiteSpace(title))
                {
                    breadcrumbs = title
                        .Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim())
                        .Where(s => !string.IsNullOrEmpty(s))
                        .ToList();
                }

                _headerService.UpdateHeader(breadcrumbs);
            }
        }

        private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
        {
            AppNavigationView.IsPaneOpen = !AppNavigationView.IsPaneOpen;
        }

        private void TitleBarLanguagePair_Click(object sender, RoutedEventArgs e)
        {
            _navigationService.Navigate(typeof(SettingsPage), parameter: "Translation");
            AppNavigationView.SelectedItem = AppNavigationView.SettingsItem;
        }

        private void TitleBarPipeline_Click(object sender, RoutedEventArgs e)
        {
            // Check if there's an active session before allowing pipeline start
            if (!_sessionService.CurrentSessionId.HasValue)
            {
                _notificationService.ShowToast("Please start a new translation session first.", "No Active Session", NotificationSeverity.Warning);
                return;
            }

            if (_pipeline.IsRunning)
            {
                _captureService.StopCapture();
                _pipeline.Stop();
            }
            else
            {
                _pipeline.Start();
                _captureService.StartCapture();
            }
            
            // Icon will be updated automatically via PropertyChanged event
        }

        private void TitleBarTheme_Click(object sender, RoutedEventArgs e)
        {
            var currentElement = Content as FrameworkElement;
            if (currentElement != null)
            {
                var currentTheme = currentElement.RequestedTheme;
                var newTheme = currentTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
                
                currentElement.RequestedTheme = newTheme;
                
                // Save theme preference
                _configurationService.SetValue("AppTheme", (int)newTheme);

                // Update toggle button state
                TitleBarThemeButtonIcon.Glyph = newTheme == ElementTheme.Dark ? "\uE706" : "\uE708"; // Update icon based on theme
            }
        }

        private void TitleBarLiveCaptions_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "ms-settings:easeofaccess-closedcaptioning",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _notificationService.ShowToast($"Failed to launch Live Captions: {ex.Message}", "Error", NotificationSeverity.Error);
            }
        }

        private void TitleBarOverlay_Click(object sender, RoutedEventArgs e)
        {
            if (_overlayService.IsVisible)
            {
                _overlayService.Hide();
            }
            else
            {
                _overlayService.Show();
            }
        }

        private void HeaderService_HeaderChanged(object? sender, EventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                Bindings.Update();
            });
        }

        private void OnNotificationReceived(object? sender, NotificationEventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                GlobalToast.Title = e.Title;
                GlobalToast.Message = e.Message;
                
                GlobalToast.Severity = e.Severity switch
                {
                    NotificationSeverity.Success => InfoBarSeverity.Success,
                    NotificationSeverity.Warning => InfoBarSeverity.Warning,
                    NotificationSeverity.Error => InfoBarSeverity.Error,
                    _ => InfoBarSeverity.Informational
                };
                
                GlobalToast.IsOpen = true;
                
                _toastTimer.Stop();
                _toastTimer.Start();
            });
        }

        private void ShellBreadcrumbBar_ItemClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
        {
            if (Breadcrumbs == null) return;
            
            int currentIndex = Breadcrumbs.Count - 1;
            if (args.Index < currentIndex)
            {
                int timesToGoBack = currentIndex - args.Index;
                for (int i = 0; i < timesToGoBack; i++)
                {
                    _navigationService.NavigateBack();
                }
            }
        }
    }
}
