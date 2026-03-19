using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TranslationAssistant.ViewModels;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TranslationAssistant.Views;

public sealed partial class HistoryPage : Page
{
    public HistoryViewModel ViewModel { get; }

    public HistoryPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(HistoryViewModel)) as HistoryViewModel
            ?? throw new InvalidOperationException("HistoryViewModel not found in DI Container.");

        this.InitializeComponent();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.OnPageActivated();
        // Fire-and-forget: non-blocking load so navigation feels instant
        _ = ViewModel.LoadHistoryAsync();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.OnPageDeactivated();
    }

    private async void OnRefreshClicked(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadHistoryAsync();
    }

    // --- Copy handlers ---

    private void OnOriginalTextTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is TextBlock tb && tb.Tag is SelectableHistoryEntry item)
        {
            ViewModel.CopyTextCommand.Execute(item.OriginalText);
        }
    }

    private void OnTranslatedTextTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is TextBlock tb && tb.Tag is SelectableHistoryEntry item)
        {
            ViewModel.CopyTextCommand.Execute(item.TranslatedText);
        }
    }

    // --- Delete with confirmation ---

    private async void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        int selectedCount = ViewModel.SelectedCount;
        string message = selectedCount > 0
            ? $"Delete {selectedCount} selected entries?"
            : "Delete ALL history entries? This cannot be undone.";

        var dialog = new ContentDialog
        {
            Title = "Confirm Delete",
            Content = message,
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.DeleteSelectedAsync();
        }
    }

    // --- Export CSV via FileSavePicker ---

    private async void OnExportClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var savePicker = new FileSavePicker();
            savePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            savePicker.FileTypeChoices.Add("CSV Files", new[] { ".csv" });
            savePicker.SuggestedFileName = $"TranslationHistory_{DateTime.Now:yyyyMMdd_HHmmss}";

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

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (ViewModel.ApplyFiltersCommand.CanExecute(null))
            ViewModel.ApplyFiltersCommand.Execute(null);
    }

    private void DatePickers_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (ViewModel.ApplyFiltersCommand.CanExecute(null))
            ViewModel.ApplyFiltersCommand.Execute(null);
    }

    private void HistoryListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        foreach (var item in e.AddedItems)
        {
            if (item is SelectableHistoryEntry entry)
                entry.IsSelected = true;
        }
        foreach (var item in e.RemovedItems)
        {
            if (item is SelectableHistoryEntry entry)
                entry.IsSelected = false;
        }
    }
}
