using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Views.Controls.Settings;

public sealed partial class ClearHistoryDialog : UserControl
{
    public class SessionOption
    {
        public Guid? Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
    }

    public Guid? SelectedSessionId => (SessionComboBox.SelectedItem as SessionOption)?.Id;

    public ClearHistoryDialog()
    {
        this.InitializeComponent();
    }

    public async System.Threading.Tasks.Task LoadSessionsAsync(ISessionService sessionService)
    {
        var sessions = await sessionService.GetAllSessionsAsync();
        var options = new List<SessionOption>
        {
            new SessionOption { Id = null, DisplayName = "All Sessions" }
        };

        // Only show sessions with history
        foreach (var session in sessions)
        {
            if (await sessionService.SessionHasHistoryAsync(session.Id))
            {
                options.Add(new SessionOption
                {
                    Id = session.Id,
                    DisplayName = session.Name
                });
            }
        }

        SessionComboBox.ItemsSource = options;
        SessionComboBox.DisplayMemberPath = "DisplayName";
        SessionComboBox.SelectedIndex = 0; // Default to "All Sessions"
    }
}
