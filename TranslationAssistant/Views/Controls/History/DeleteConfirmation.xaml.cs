using System;
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Controls.History;

public sealed partial class DeleteConfirmation : UserControl
{
    public ObservableCollection<SessionListItem> AvailableSessionsInternal { get; } = new();

    public DeleteConfirmation()
    {
        this.InitializeComponent();
    }

    public void SetAvailableSessions(ObservableCollection<SessionListItem> sessions)
    {
        AvailableSessionsInternal.Clear();
        foreach (var session in sessions)
        {
            AvailableSessionsInternal.Add(session);
        }
    }

    public Guid? SelectedSessionId
    {
        get
        {
            if (SessionSelector.SelectedValue is Guid guid)
                return guid;
            return null;
        }
    }

    public HistoryTimeRange SelectedRange
    {
        get
        {
            var tag = (TimeRangeOptions.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Last24Hours";
            return tag switch
            {
                "LastHour"    => HistoryTimeRange.LastHour,
                "Last24Hours" => HistoryTimeRange.Last24Hours,
                "Last7Days"   => HistoryTimeRange.Last7Days,
                "Last4Weeks"  => HistoryTimeRange.Last4Weeks,
                "CustomRange" => HistoryTimeRange.CustomRange,
                "AllTime"     => HistoryTimeRange.AllTime,
                _             => HistoryTimeRange.Last24Hours
            };
        }
    }

    public DateTime? CustomStartUtc => CustomStartDate.Date?.UtcDateTime;
    public DateTime? CustomEndUtc   => CustomEndDate.Date?.UtcDateTime.Date.AddDays(1).AddTicks(-1);

    public void ShowValidationError(string message)
    {
        ValidationMessage.Message = message;
        ValidationMessage.IsOpen = true;
    }

    public void HideValidationError() => ValidationMessage.IsOpen = false;

    private void TimeRangeOptions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Guard: SelectionChanged fires during InitializeComponent() when SelectedIndex is set,
        // before named elements are assigned by the XAML runtime.
        if (CustomRangePanel is null) return;

        var tag = (TimeRangeOptions.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        CustomRangePanel.Visibility = tag == "CustomRange"
            ? Visibility.Visible
            : Visibility.Collapsed;

        HideValidationError();
    }
}
