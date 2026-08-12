using System;
using System.ComponentModel;
using DevWinUI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Helpers;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant;

public sealed partial class OverlayWindow : Window
{
    public OverlayViewModel ViewModel { get; }

    private AppWindow _appWindow;
    private IntPtr _hWnd;
    private bool _isDocking = false;
    private int _maxOverlayHeight = 500;

    public OverlayWindow(OverlayViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        UpdateDragRegion();

        _hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hWnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        SystemBackdrop = new TransparentBackdrop();

        SetupWindowProperties();
        RestoreWindowPosition();

        _appWindow.Changed += OnAppWindowChanged;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        ApplyClickThrough(ViewModel.ClickThroughEnabled);
    }

    private void SetupWindowProperties()
    {
        _appWindow.IsShownInSwitchers = false;
        _appWindow.Title = "Translation Overlay";

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = ViewModel.IsTopmost;
            presenter.IsResizable = true;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.SetBorderAndTitleBar(true, false);
        }
    }

    private void RestoreWindowPosition()
    {
        int savedX = ViewModel.WindowX;
        int savedY = ViewModel.WindowY;
        int savedWidth = ViewModel.WindowWidth;
        int savedHeight = ViewModel.WindowHeight;

        var requestedRect = new Windows.Graphics.RectInt32(savedX, savedY, savedWidth, savedHeight);
        var displayArea = DisplayArea.GetFromRect(requestedRect, DisplayAreaFallback.Nearest);

        bool isVisible = true;
        if (displayArea != null && displayArea.WorkArea.X != 0 && displayArea.WorkArea.Y != 0)
        {
            if (savedX >= displayArea.WorkArea.Width + displayArea.WorkArea.X || savedX + savedWidth <= displayArea.WorkArea.X ||
                savedY >= displayArea.WorkArea.Height + displayArea.WorkArea.Y || savedY + savedHeight <= displayArea.WorkArea.Y)
                isVisible = false;
        }
        if (savedX == 0 && savedY == 0) isVisible = false;

        if (isVisible && displayArea != null)
            _appWindow.MoveAndResize(requestedRect);
        else
            _appWindow.Resize(new Windows.Graphics.SizeInt32(960, 200));

        if (ViewModel.DockMode != "None")
            EnforceDocking();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(OverlayViewModel.IsTopmost):    
                if (_appWindow.Presenter is OverlappedPresenter p)
                    p.IsAlwaysOnTop = ViewModel.IsTopmost;
                break;

            case nameof(OverlayViewModel.ParsedBackgroundColor):
            case nameof(OverlayViewModel.Opacity):
                // XAML binding handles visual updates 
                break;

            case nameof(OverlayViewModel.ClickThroughEnabled):
                ApplyClickThrough(ViewModel.ClickThroughEnabled);
                break;

            case nameof(OverlayViewModel.DockMode):
            case nameof(OverlayViewModel.DockMargin):
                if (ViewModel.DockMode != "None")
                    EnforceDocking();
                UpdateDragRegion();
                break;
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPositionChange || args.DidSizeChange)
        {
            if (args.DidSizeChange && sender.Size.Height > _maxOverlayHeight)
            {
                // Force it back under the max height immediately to prevent growing
                _appWindow.Resize(new Windows.Graphics.SizeInt32(sender.Size.Width, _maxOverlayHeight));
            }

            if (!_isDocking)
            {
                ViewModel.WindowX = sender.Position.X;
                ViewModel.WindowY = sender.Position.Y;
            }
            ViewModel.WindowWidth = sender.Size.Width;
            ViewModel.WindowHeight = sender.Size.Height;

            if (ViewModel.DockMode != "None" && !_isDocking)
                EnforceDocking();
        }
    }

    private void ApplyClickThrough(bool enabled)
    {
        var exStyle = WindowsInterop.GetWindowLongPtr(_hWnd, WindowsInterop.GWL_EXSTYLE).ToInt64();
        if (enabled)
        {
            var newStyle = exStyle | WindowsInterop.WS_EX_LAYERED | WindowsInterop.WS_EX_TRANSPARENT;
            WindowsInterop.SetWindowLongPtr(_hWnd, WindowsInterop.GWL_EXSTYLE, new IntPtr(newStyle));
        }
        else
        {
            var newStyle = exStyle & ~(long)WindowsInterop.WS_EX_TRANSPARENT;
            WindowsInterop.SetWindowLongPtr(_hWnd, WindowsInterop.GWL_EXSTYLE, new IntPtr(newStyle));
        }
    }

    private void EnforceDocking()
    {
        if (_appWindow == null) return;

        var currentRect = new Windows.Graphics.RectInt32(
            _appWindow.Position.X, _appWindow.Position.Y,
            _appWindow.Size.Width, _appWindow.Size.Height);

        var displayArea = DisplayArea.GetFromRect(currentRect, DisplayAreaFallback.Primary);
        if (displayArea == null) return;

        var workArea = displayArea.WorkArea;
        int dockedX = workArea.X + (workArea.Width - _appWindow.Size.Width) / 2;
        int margin = ViewModel.DockMargin;
        int dockedY = ViewModel.DockMode == "Top"
            ? workArea.Y + margin
            : workArea.Y + workArea.Height - _appWindow.Size.Height - margin;

        if (_appWindow.Position.X == dockedX && _appWindow.Position.Y == dockedY)
            return;

        _isDocking = true;
        try
        {
            _appWindow.Move(new Windows.Graphics.PointInt32(dockedX, dockedY));
            ViewModel.WindowX = dockedX;
            ViewModel.WindowY = dockedY;
        }
        finally
        {
            _isDocking = false;
        }
    }

    private void UpdateDragRegion()
    {
        if (ViewModel.DockMode == "None")
        {
            SetTitleBar(OverlayContainer);
        }
        else
        {
            // If Docked, dummy region prevents dragging of the main content
            SetTitleBar(DummyDragRegion);
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var navService = (App.Current as App)?.Host.Services.GetService(typeof(INavigationService)) as INavigationService;
        if (navService != null)
        {
            navService.Navigate(typeof(TranslationAssistant.Views.Pages.SettingsPage));

            // Bring MainWindow to front
            var mainWindow = (App.Current as App)?.MainAppWindow;
            if (mainWindow != null)
            {
                mainWindow.Activate();
            }
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
    }

    private void ControlButton_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Microsoft.UI.Xaml.Controls.Button btn) btn.Opacity = 1.0;
    }

    private void ControlButton_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Microsoft.UI.Xaml.Controls.Button btn) btn.Opacity = 0.5;
    }
}
