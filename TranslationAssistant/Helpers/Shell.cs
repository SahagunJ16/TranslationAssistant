using Microsoft.UI.Xaml;

namespace TranslationAssistant.Helpers;

public static class Shell
{
    public static readonly DependencyProperty HeaderTitleProperty =
        DependencyProperty.RegisterAttached(
            "HeaderTitle",
            typeof(string),
            typeof(Shell),
            new PropertyMetadata(null));

    public static string? GetHeaderTitle(DependencyObject obj) =>
        (string?)obj.GetValue(HeaderTitleProperty);

    public static void SetHeaderTitle(DependencyObject obj, string? value) =>
        obj.SetValue(HeaderTitleProperty, value);

}
