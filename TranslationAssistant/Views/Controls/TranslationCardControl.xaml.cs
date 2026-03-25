using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Views.Controls;

public sealed partial class TranslationCardControl : UserControl
{
    private readonly INotificationService _notificationService;

    public TranslationCardControl()
    {
        this.InitializeComponent();

        _notificationService = (global::TranslationAssistant.App.Current as global::TranslationAssistant.App)!.Host.Services.GetService(typeof(INotificationService)) as INotificationService
            ?? throw new InvalidOperationException("INotificationService not found.");

        this.Loaded += (s, e) =>
        {
            if (OriginalTextStyle == null && Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("CaptionTextBlockStyle", out var originalStyle))
            {
                OriginalTextStyle = originalStyle as Style;
            }
            if (TranslatedTextStyle == null && Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("BodyTextBlockStyle", out var translatedStyle))
            {
                TranslatedTextStyle = translatedStyle as Style;
            }
        };
    }

    public static readonly DependencyProperty OriginalTextProperty =
        DependencyProperty.Register(nameof(OriginalText), typeof(string), typeof(TranslationCardControl), new PropertyMetadata(string.Empty));

    public string OriginalText
    {
        get => (string)GetValue(OriginalTextProperty);
        set => SetValue(OriginalTextProperty, value);
    }

    public static readonly DependencyProperty TranslatedTextProperty =
        DependencyProperty.Register(nameof(TranslatedText), typeof(string), typeof(TranslationCardControl), new PropertyMetadata(string.Empty));

    public string TranslatedText
    {
        get => (string)GetValue(TranslatedTextProperty);
        set => SetValue(TranslatedTextProperty, value);
    }

    public static readonly DependencyProperty OriginalTextStyleProperty =
        DependencyProperty.Register(nameof(OriginalTextStyle), typeof(Style), typeof(TranslationCardControl), new PropertyMetadata(null));

    public Style? OriginalTextStyle
    {
        get => (Style?)GetValue(OriginalTextStyleProperty);
        set => SetValue(OriginalTextStyleProperty, value);
    }

    public static readonly DependencyProperty TranslatedTextStyleProperty =
        DependencyProperty.Register(nameof(TranslatedTextStyle), typeof(Style), typeof(TranslationCardControl), new PropertyMetadata(null));

    public Style? TranslatedTextStyle
    {
        get => (Style?)GetValue(TranslatedTextStyleProperty);
        set => SetValue(TranslatedTextStyleProperty, value);
    }

    public static readonly DependencyProperty TargetLanguageProperty =
        DependencyProperty.Register(nameof(TargetLanguage), typeof(string), typeof(TranslationCardControl), new PropertyMetadata(string.Empty));

    public string TargetLanguage
    {
        get => (string)GetValue(TargetLanguageProperty);
        set => SetValue(TargetLanguageProperty, value);
    }

    public static readonly DependencyProperty ApiNameProperty =
        DependencyProperty.Register(nameof(ApiName), typeof(string), typeof(TranslationCardControl), new PropertyMetadata(string.Empty));

    public string ApiName
    {
        get => (string)GetValue(ApiNameProperty);
        set => SetValue(ApiNameProperty, value);
    }

    public static readonly DependencyProperty TimestampProperty =
        DependencyProperty.Register(nameof(Timestamp), typeof(string), typeof(TranslationCardControl), new PropertyMetadata(string.Empty));

    public string Timestamp
    {
        get => (string)GetValue(TimestampProperty);
        set => SetValue(TimestampProperty, value);
    }

    public static Visibility FooterVisibility(string? lang, string? api, string? time)
    {
        return (!string.IsNullOrWhiteSpace(lang) || !string.IsNullOrWhiteSpace(api) || !string.IsNullOrWhiteSpace(time))
            ? Visibility.Visible : Visibility.Collapsed;
    }

    public static Visibility DotVisibility(string? leftStr, string? rightStr)
    {
        return (!string.IsNullOrWhiteSpace(leftStr) && !string.IsNullOrWhiteSpace(rightStr))
            ? Visibility.Visible : Visibility.Collapsed;
    }

    public static Visibility StringToVis(string? val)
    {
        return string.IsNullOrWhiteSpace(val) ? Visibility.Collapsed : Visibility.Visible;
    }

    public static bool StringToBool(string? val)
    {
        return !string.IsNullOrWhiteSpace(val);
    }

    private void CopyOriginal_Click(object sender, RoutedEventArgs e)
    {
        CopyToClipboard(OriginalText);
    }

    private void CopyTranslated_Click(object sender, RoutedEventArgs e)
    {
        CopyToClipboard(TranslatedText);
    }

    private void CopyToClipboard(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
        dataPackage.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);

        _notificationService.ShowToast("Copied to clipboard", severity: NotificationSeverity.Informational);
    }
}
