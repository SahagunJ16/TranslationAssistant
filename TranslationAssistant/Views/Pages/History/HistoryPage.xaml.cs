using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TranslationAssistant.ViewModels;
using TranslationAssistant.Views.Controls.History;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TranslationAssistant.Views.Pages.History;

public sealed partial class HistoryPage : Page
{
    public HistoryViewModel ViewModel { get; }

    public HistoryPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(HistoryViewModel)) as HistoryViewModel
            ?? throw new InvalidOperationException("HistoryViewModel not found in DI Container.");

        this.InitializeComponent();
        GroupedCVS.Source = ViewModel.GroupedEntries;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.OnPageActivated();
        await ViewModel.LoadSessionsAsync();
        await ViewModel.LoadHistoryAsync();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.OnPageDeactivated();
    }


    // --- Search ---

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (ViewModel.ApplyFiltersCommand.CanExecute(null))
            ViewModel.ApplyFiltersCommand.Execute(null);
    }

    private void PageSizeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PageSizeComboBox?.SelectedItem is ComboBoxItem item && 
            item.Tag is string tagStr && 
            int.TryParse(tagStr, out int pageSize))
        {
            ViewModel.PageSize = pageSize;
        }
    }

    // --- Clear History ---

    private async void OnClearHistoryClicked(object sender, RoutedEventArgs e)
    {
        var content = new DeleteConfirmation();
        content.SetAvailableSessions(ViewModel.AvailableSessions);

        var dialog = new ContentDialog
        {
            Title = "Clear Translation History",
            Content = content,
            PrimaryButtonText = "Clear",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot
        };

        dialog.PrimaryButtonClick += (s, args) =>
        {
            content.HideValidationError();

            if (content.SelectedRange == HistoryTimeRange.CustomRange &&
                content.CustomStartUtc == null && content.CustomEndUtc == null)
            {
                content.ShowValidationError("Please select at least a start or end date.");
                args.Cancel = true;
            }
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary) return;

        await ViewModel.ClearHistoryByRangeAsync(
            content.SelectedRange,
            content.SelectedSessionId,
            content.CustomStartUtc,
            content.CustomEndUtc);
    }

    // --- Export CSV via FileSavePicker ---

    private async void OnExportClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var savePicker = new FileSavePicker();
            savePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            savePicker.FileTypeChoices.Add("CSV Files", new[] { ".csv" });
            savePicker.SuggestedFileName = ViewModel.GetExportFilename();

            var mainWindow = (App.Current as App)?.MainAppWindow;
            if (mainWindow != null)
            {
                var hWnd = WindowNative.GetWindowHandle(mainWindow);
                InitializeWithWindow.Initialize(savePicker, hWnd);
            }

            var file = await savePicker.PickSaveFileAsync();
            if (file != null)
            {
                using var stream = await file.OpenStreamForWriteAsync();
                stream.SetLength(0);
                await ViewModel.ExportToStreamAsync(stream);
            }
        }
        catch (Exception ex)
        {
            var errorDialog = new ContentDialog
            {
                Title = "Export Failed",
                Content = $"Could not export history: {ex.Message}",
                CloseButtonText = "OK",
                XamlRoot = this.XamlRoot
            };
            await errorDialog.ShowAsync();
        }
    }
}
