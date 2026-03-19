using System;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Infrastructure.Diagnostics;

public sealed partial class DiagnosticsService : IDiagnosticsService
{
    private readonly ILogger<DiagnosticsService> _logger;
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _logBuffer = new();
    private const int MaxLogCount = 1000;
    
    private readonly string _logFilePath;
    private readonly object _fileLock = new();

    public event EventHandler<string>? LogAdded;

    // Regex to detect potential API key patterns (long alphanumeric strings, sk-... tokens, etc.)
    [GeneratedRegex(@"(sk-[a-zA-Z0-9]{20,}|[a-zA-Z0-9]{32,})", RegexOptions.Compiled)]
    private static partial Regex ApiKeyPattern();

    public DiagnosticsService(ILogger<DiagnosticsService> logger)
    {
        _logger = logger;
        
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = System.IO.Path.Combine(appData, "TranslationAssistant");
        System.IO.Directory.CreateDirectory(appFolder);
        _logFilePath = System.IO.Path.Combine(appFolder, "diagnostics.log");

        // Clear log on startup
        if (System.IO.File.Exists(_logFilePath))
        {
            System.IO.File.Delete(_logFilePath);
        }
    }

    private void AddLog(string log)
    {
        // Scrub any potential API keys before storing
        var scrubbedLog = ApiKeyPattern().Replace(log, "[REDACTED]");

        _logBuffer.Enqueue(scrubbedLog);
        while (_logBuffer.Count > MaxLogCount)
        {
            _logBuffer.TryDequeue(out _);
        }
        
        try
        {
            lock (_fileLock)
            {
                System.IO.File.AppendAllText(_logFilePath, scrubbedLog + Environment.NewLine);
            }
        }
        catch { /* Best effort logging */ }

        LogAdded?.Invoke(this, scrubbedLog);
    }

    public void LogInformation(string message)
    {
        _logger.LogInformation(message);
        AddLog($"[INFO] {DateTime.UtcNow:O}: {message}");
    }

    public void LogWarning(string message)
    {
        _logger.LogWarning(message);
        AddLog($"[WARN] {DateTime.UtcNow:O}: {message}");
    }

    public void LogError(string message, Exception? exception = null)
    {
        if (exception != null)
        {
            _logger.LogError(exception, message);
            AddLog($"[ERROR] {DateTime.UtcNow:O}: {message}\nException:\n{exception.ToString()}");
        }
        else
        {
            _logger.LogError(message);
            AddLog($"[ERROR] {DateTime.UtcNow:O}: {message}");
        }
    }

    public IReadOnlyList<string> GetLogs()
    {
        return _logBuffer.ToArray();
    }

    public void ClearLogs()
    {
        while (_logBuffer.TryDequeue(out _)) { }
        
        try
        {
            lock (_fileLock)
            {
                if (System.IO.File.Exists(_logFilePath))
                {
                    System.IO.File.Delete(_logFilePath);
                }
            }
        }
        catch { /* Best effort */ }
    }
}
