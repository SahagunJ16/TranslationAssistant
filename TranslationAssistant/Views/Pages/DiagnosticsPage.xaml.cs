using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Pages;

public sealed partial class DiagnosticsPage : Page
{
    public DiagnosticsViewModel ViewModel { get; }

    public DiagnosticsPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(DiagnosticsViewModel)) as DiagnosticsViewModel 
            ?? throw new System.InvalidOperationException("DiagnosticsViewModel not found in DI Container.");
            
        this.InitializeComponent();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.LoadLogs();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }

    private async void ExportLogs_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.FormattedLogs)) return;

        var savePicker = new Windows.Storage.Pickers.FileSavePicker();
        var window = (App.Current as App)!.MainAppWindow;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hwnd);

        savePicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
        savePicker.FileTypeChoices.Add("Text File", new System.Collections.Generic.List<string>() { ".txt" });
        savePicker.SuggestedFileName = $"diagnostics_export_{System.DateTime.Now:yyyyMMdd_HHmmss}.txt";

        var file = await savePicker.PickSaveFileAsync();
        if (file != null)
        {
            await Windows.Storage.FileIO.WriteTextAsync(file, ViewModel.FormattedLogs);
        }
    }
}
