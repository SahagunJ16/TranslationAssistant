using CommunityToolkit.Mvvm.ComponentModel;

namespace TranslationAssistant.ViewModels;

/// <summary>
/// ViewModel for the main shell window.
/// Navigation routing is handled directly by MainWindow code-behind
/// via INavigationService, so this ViewModel is deliberately minimal.
/// It exists as the DI-resolved DataContext for MainWindow.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
}
