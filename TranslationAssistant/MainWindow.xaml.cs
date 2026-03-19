using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Navigation;
using TranslationAssistant.ViewModels;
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
        private bool _logCardsVisible = true;

        private int MinWindowWidth = 1440;
        private int MinWindowHeight = 1080;

        private int InitialWindowWidth = 1440;
        private int InitialWindowHeight = 1080;

        public ShellViewModel ViewModel { get; }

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

            InitializeComponent();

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

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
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
            _navigationService.Navigate(typeof(Views.LivePage));
            AppNavigationView.SelectedItem = AppNavigationView.MenuItems[0];
        }

        private void AppNavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (args.InvokedItemContainer.IsSelected)
                return;

            if (args.IsSettingsInvoked)
            {
                _navigationService.Navigate(typeof(Views.SettingsPage));
            }
            else
            {
                var tag = args.InvokedItemContainer.Tag?.ToString();
                switch (tag)
                {
                    case "Live":
                        _navigationService.Navigate(typeof(Views.LivePage));
                        break;
                    case "History":
                        _navigationService.Navigate(typeof(Views.HistoryPage));
                        break;
                    case "Providers":
                        _navigationService.Navigate(typeof(Views.Pages.ProvidersPage));
                        break;
                    case "Diagnostics":
                        _navigationService.Navigate(typeof(Views.DiagnosticsPage));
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
            if (e.SourcePageType == typeof(Views.SettingsPage))
            {
                AppNavigationView.SelectedItem = AppNavigationView.SettingsItem;
            }
            else if (e.SourcePageType == typeof(Views.LivePage))
            {
                AppNavigationView.SelectedItem = NavLive;
            }
            else if (e.SourcePageType == typeof(Views.HistoryPage))
            {
                AppNavigationView.SelectedItem = NavHistory;
            }
            else if (e.SourcePageType == typeof(Views.Pages.ProvidersPage))
            {
                AppNavigationView.SelectedItem = NavProviders;
            }
            else if (e.SourcePageType == typeof(Views.DiagnosticsPage))
            {
                AppNavigationView.SelectedItem = NavDiagnostics;
            }
        }

        private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
        {
            AppNavigationView.IsPaneOpen = !AppNavigationView.IsPaneOpen;
        }

        private void TitleBarPipeline_Click(object sender, RoutedEventArgs e)
        {
            if (_pipeline.IsRunning)
            {
                _captureService.StopCapture();
                _pipeline.Stop();
                TitleBarPipelineIcon.Glyph = "\uE768"; // Play
            }
            else
            {
                _pipeline.Start();
                _captureService.StartCapture();
                TitleBarPipelineIcon.Glyph = "\uE71A"; // Stop
            }
        }

        private void TitleBarOverlay_Click(object sender, RoutedEventArgs e)
        {
            if (_overlayService.IsVisible)
            {
                _overlayService.Hide();
                TitleBarOverlayIcon.Glyph = "\uE8A7"; // ClosedCaption Off
            }
            else
            {
                _overlayService.Show();
                TitleBarOverlayIcon.Glyph = "\uE8A6"; // ClosedCaption On
            }
        }

        /// <summary>
        /// Raised when Log Cards button is clicked. Sets a public flag that LivePage reads.
        /// </summary>
        public bool LogCardsVisible
        {
            get => _logCardsVisible;
            set => _logCardsVisible = value;
        }

        public event EventHandler<bool>? LogCardsVisibilityChanged;

        private void TitleBarLogCards_Click(object sender, RoutedEventArgs e)
        {
            _logCardsVisible = !_logCardsVisible;
            TitleBarLogCardsIcon.Glyph = _logCardsVisible ? "\uE81C" : "\uE7BA"; // History vs Hide
            LogCardsVisibilityChanged?.Invoke(this, _logCardsVisible);
        }
    }
}
