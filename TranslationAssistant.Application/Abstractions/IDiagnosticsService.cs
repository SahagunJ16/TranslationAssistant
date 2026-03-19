using System;

using System.Collections.Generic;

namespace TranslationAssistant.Application.Abstractions;

public interface IDiagnosticsService
{
    void LogInformation(string message);
    void LogWarning(string message);
    void LogError(string message, Exception? exception = null);
    
    IReadOnlyList<string> GetLogs();
    void ClearLogs();
    event EventHandler<string> LogAdded;
}
