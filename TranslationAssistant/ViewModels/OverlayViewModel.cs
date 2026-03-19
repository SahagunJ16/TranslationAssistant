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
    }

    partial void OnFontSizeChanged(double value) => _configurationService.SetValue("OverlayFontSize", value.ToString("F1"));
    partial void OnOpacityChanged(double value) => _configurationService.SetValue("OverlayOpacity", value.ToString("F2"));
    partial void OnIsTopmostChanged(bool value) => _configurationService.SetValue("OverlayIsTopmost", value.ToString());
    partial void OnWindowXChanged(int value) => _configurationService.SetValue("OverlayWindowX", value.ToString());
    partial void OnWindowYChanged(int value) => _configurationService.SetValue("OverlayWindowY", value.ToString());
    partial void OnWindowWidthChanged(int value) => _configurationService.SetValue("OverlayWindowWidth", value.ToString());
    partial void OnWindowHeightChanged(int value) => _configurationService.SetValue("OverlayWindowHeight", value.ToString());
}
