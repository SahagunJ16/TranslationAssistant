using System;

namespace TranslationAssistant.Application.Abstractions;

public enum NotificationSeverity
{
    Informational,
    Success,
    Warning,
    Error
}

public class NotificationEventArgs : EventArgs
{
    public string Message { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public NotificationSeverity Severity { get; set; } = NotificationSeverity.Informational;
}

public interface INotificationService
{
    event EventHandler<NotificationEventArgs>? NotificationReceived;
    void ShowToast(string message, string title = "", NotificationSeverity severity = NotificationSeverity.Informational);
}
