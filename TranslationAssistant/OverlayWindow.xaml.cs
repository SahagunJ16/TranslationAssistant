using System;
using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant
{
    /// <summary>
    /// A compact floating window that displays the latest translation.
    /// Configured to be always-on-top with a compact footprint.
    /// Draggable via its title bar.
    /// </summary>
    public sealed partial class OverlayWindow : Window
    {
        public OverlayViewModel ViewModel { get; }

        public OverlayWindow(OverlayViewModel viewModel)
        {
            ViewModel = viewModel;
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);

            // Safe restoration bounds checking
            int savedX = ViewModel.WindowX;
            int savedY = ViewModel.WindowY;
            int savedWidth = ViewModel.WindowWidth;
            int savedHeight = ViewModel.WindowHeight;

            // Use DisplayArea to check if coordinates are strictly visible on ANY active monitor
            var requestedRect = new Windows.Graphics.RectInt32(savedX, savedY, savedWidth, savedHeight);
            var displayArea = DisplayArea.GetFromRect(requestedRect, DisplayAreaFallback.Nearest);
            
            bool isVisible = true;
            if (displayArea != null && displayArea.WorkArea.X != 0 && displayArea.WorkArea.Y != 0)
            {
               // Basic bounds check (if completely outside the primary or nearest display work area, reset it)
               if (savedX >= displayArea.WorkArea.Width + displayArea.WorkArea.X || savedX + savedWidth <= displayArea.WorkArea.X ||
                   savedY >= displayArea.WorkArea.Height + displayArea.WorkArea.Y || savedY + savedHeight <= displayArea.WorkArea.Y)
               {
                   isVisible = false;
               }
            }
            if (savedX == 0 && savedY == 0) isVisible = false; // Never been saved or intentionally 0,0 default

            if (isVisible && displayArea != null)
            {
                appWindow.MoveAndResize(requestedRect);
            }
            else
            {
                // Fallback: Default size, centered automatically by WinUI
                appWindow.Resize(new Windows.Graphics.SizeInt32(960, 240));
            }

            appWindow.IsShownInSwitchers = false;
            appWindow.Title = "Translation Overlay";

            // FUTURE: [Lock Position]
            // To implement, prevent ViewModel.WindowX/Y from updating or revert the AppWindow
            // bounds if the setting is checked. Or disable the custom titlebar drag region entirely.
            appWindow.Changed += (AppWindow sender, AppWindowChangedEventArgs args) =>
            {
                if (args.DidPositionChange || args.DidSizeChange)
                {
                    ViewModel.WindowX = sender.Position.X;
                    ViewModel.WindowY = sender.Position.Y;
                    ViewModel.WindowWidth = sender.Size.Width;
                    ViewModel.WindowHeight = sender.Size.Height;
                }
            };

            // FUTURE: [Click-through Mode]
            // To implement, use P/Invoke SetWindowLong to add WS_EX_TRANSPARENT 
            // and WS_EX_LAYERED to the HWND extended window styles. This prevents hit testing.

            // Set always-on-top via the presenter
            if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = ViewModel.IsTopmost;
                presenter.IsResizable = true;
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
                // Keep the title bar hidden
                presenter.SetBorderAndTitleBar(false, false);
            }

            ViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(OverlayViewModel.IsTopmost))
                {
                    if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p)
                    {
                        p.IsAlwaysOnTop = ViewModel.IsTopmost;
                    }
                }
            };
        }
    }
}
