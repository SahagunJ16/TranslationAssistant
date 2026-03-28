using CommunityToolkit.Mvvm.ComponentModel;

using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// ViewModel for the floating overlay window.
/// Receives translated text updates and exposes them for binding.
/// </summary>
public sealed partial class OverlayViewModel : ObservableObject
{
    private readonly IConfigurationService _configurationService;

    [ObservableProperty]
    private string _translatedText = string.Empty;

    [ObservableProperty]
    private double _fontSize;

    [ObservableProperty]
    private double _opacity;

    // Computed Properties for XAML Binds
    public Windows.UI.Text.FontWeight ActualFontWeight => IsFontBold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
    public Microsoft.UI.Xaml.Visibility OriginalVisibility => ShowOriginal ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    public double OriginalFontSize => System.Math.Max(10, FontSize * 0.7);

    public Windows.UI.Color ParsedBackgroundColor
    {
        get
        {
            var fallback = Microsoft.UI.Colors.Black;
            if (string.IsNullOrEmpty(BackgroundColor)) return fallback;
            try
            {
                var colorProperty = typeof(Microsoft.UI.Colors).GetProperty(BackgroundColor, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (colorProperty != null && colorProperty.GetValue(null) is Windows.UI.Color colorValue)
                {
                    return colorValue;
                }
            }
            catch {}
            return fallback;
        }
    }

    public Microsoft.UI.Xaml.Media.Brush ActualBackground
    {
        get
        {
            var bg = ParsedBackgroundColor;
            byte alpha = (byte)System.Math.Clamp(Opacity * 255, 0, 255);
            return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(alpha, bg.R, bg.G, bg.B));
        }
    }

    public Microsoft.UI.Xaml.Media.Brush ActualFontColor
    {
        get
        {
            var bg = ParsedBackgroundColor;
            // Standard perceived luminance formula
            double luminance = (0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B);
            
            if (luminance > 128)
                return new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
            else
                return new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White);
        }
    }

    public Microsoft.UI.Xaml.Visibility ControlButtonsVisibility => ClickThroughEnabled ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;

    [ObservableProperty]
    private bool _isTopmost;

    [ObservableProperty]
    private int _windowX;

    [ObservableProperty]
    private int _windowY;

    [ObservableProperty]
    private int _windowWidth;

    [ObservableProperty]
    private int _windowHeight;

    [ObservableProperty]
    private bool _clickThroughEnabled;

    [ObservableProperty]
    private bool _showOriginal;

    [ObservableProperty]
    private string _dockMode = "None"; // "None", "Top", "Bottom"

    [ObservableProperty]
    private int _dockMargin;

    [ObservableProperty]
    private string _backgroundColor = "Black";

    [ObservableProperty]
    private bool _isFontBold;

    [ObservableProperty]
    private string _originalText = string.Empty;

    public OverlayViewModel(IConfigurationService configurationService)
    {
        _configurationService = configurationService;
        
        if (double.TryParse(_configurationService.GetValue("OverlayFontSize", "24.0"), out double fs))
            FontSize = fs;
        else 
            FontSize = 24.0;
            
        if (double.TryParse(_configurationService.GetValue("OverlayOpacity", "0.85"), out double op))
            Opacity = op;
        else 
            Opacity = 0.85;
            
        if (bool.TryParse(_configurationService.GetValue("OverlayIsTopmost", "True"), out bool top))
            IsTopmost = top;
        else 
            IsTopmost = true;

        if (int.TryParse(_configurationService.GetValue("OverlayWindowX", "0"), out int x))
            WindowX = x;
            
        if (int.TryParse(_configurationService.GetValue("OverlayWindowY", "0"), out int y))
            WindowY = y;
            
        if (int.TryParse(_configurationService.GetValue("OverlayWindowWidth", "960"), out int w) && w > 0)
            WindowWidth = w;
        else
            WindowWidth = 960;
            
        if (int.TryParse(_configurationService.GetValue("OverlayWindowHeight", "240"), out int h) && h > 0)
            WindowHeight = h;
        else
            WindowHeight = 240;

        ClickThroughEnabled = _configurationService.GetValue("OverlayClickThrough", false);
        ShowOriginal = _configurationService.GetValue("OverlayShowOriginal", false);
        DockMode = _configurationService.GetValue("OverlayDockMode", "None");
        
        if (int.TryParse(_configurationService.GetValue("OverlayDockMargin", "20"), out int margin))
            DockMargin = margin;
        else
            DockMargin = 20;

        BackgroundColor = _configurationService.GetValue("OverlayBackgroundColor", "Black");
        IsFontBold = _configurationService.GetValue("OverlayIsFontBold", false);
    }

    partial void OnFontSizeChanged(double value) 
    {
        _configurationService.SetValue("OverlayFontSize", value.ToString("F1"));
        OnPropertyChanged(nameof(OriginalFontSize));
    }
    partial void OnOpacityChanged(double value)
    {
        _configurationService.SetValue("OverlayOpacity", value.ToString("F2"));
        OnPropertyChanged(nameof(ActualBackground));
    }
    partial void OnIsTopmostChanged(bool value) => _configurationService.SetValue("OverlayIsTopmost", value.ToString());
    partial void OnWindowXChanged(int value) => _configurationService.SetValue("OverlayWindowX", value.ToString());
    partial void OnWindowYChanged(int value) => _configurationService.SetValue("OverlayWindowY", value.ToString());
    partial void OnWindowWidthChanged(int value) => _configurationService.SetValue("OverlayWindowWidth", value.ToString());
    partial void OnWindowHeightChanged(int value) => _configurationService.SetValue("OverlayWindowHeight", value.ToString());
    
    partial void OnClickThroughEnabledChanged(bool value) 
    {
        _configurationService.SetValue("OverlayClickThrough", value);
        OnPropertyChanged(nameof(ControlButtonsVisibility));
    }
    partial void OnShowOriginalChanged(bool value) 
    {
        _configurationService.SetValue("OverlayShowOriginal", value);
        OnPropertyChanged(nameof(OriginalVisibility));
    }
    partial void OnDockModeChanged(string value) 
    {
        _configurationService.SetValue("OverlayDockMode", value);
    }
    partial void OnDockMarginChanged(int value) => _configurationService.SetValue("OverlayDockMargin", value.ToString());
    partial void OnBackgroundColorChanged(string value) 
    {
        _configurationService.SetValue("OverlayBackgroundColor", value);
        OnPropertyChanged(nameof(ParsedBackgroundColor));
        OnPropertyChanged(nameof(ActualBackground));
        OnPropertyChanged(nameof(ActualFontColor));
    }
    partial void OnIsFontBoldChanged(bool value) 
    {
        _configurationService.SetValue("OverlayIsFontBold", value);
        OnPropertyChanged(nameof(ActualFontWeight));
    }
}
