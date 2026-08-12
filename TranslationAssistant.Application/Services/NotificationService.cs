using System;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Application.Services;

public class NotificationService : INotificationService
{
    public event EventHandler<NotificationEventArgs>? NotificationReceived;

    public void ShowToast(string message, string title = "", NotificationSeverity severity = NotificationSeverity.Informational)
    {
        NotificationReceived?.Invoke(this, new NotificationEventArgs
        {
            Message = message,
            Title = title,
            Severity = severity
        });
    }
}
