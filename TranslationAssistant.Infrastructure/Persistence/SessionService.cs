using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Infrastructure.Persistence;

public sealed class SessionService : ISessionService
{
    private readonly AppDbContext _dbContext;
    private readonly IConfigurationService _configurationService;
    private readonly IDiagnosticsService _diagnostics;

    private Guid? _currentSessionId;

    public Guid? CurrentSessionId => _currentSessionId;

    public event EventHandler<Session>? CurrentSessionChanged;

    public SessionService(
        AppDbContext dbContext,
        IConfigurationService configurationService,
        IDiagnosticsService diagnostics)
    {
        _dbContext = dbContext;
        _configurationService = configurationService;
        _diagnostics = diagnostics;
    }

    public async Task<Session> CreateNewSessionAsync(string? customName = null)
    {
        try
        {
            var now = DateTime.UtcNow;
            var localNow = now.ToLocalTime();

            var sessionName = customName ?? $"Session - {localNow:MMM d, yyyy HH:mm}";

            // Mark all existing sessions as inactive in a single query
            await _dbContext.Database.ExecuteSqlAsync($"UPDATE Sessions SET IsActive = 0 WHERE IsActive = 1");

            var session = new Session
            {
                Id = Guid.NewGuid(),
                Name = sessionName,
                StartedAt = now,
                IsActive = true
            };

            await _dbContext.Sessions.AddAsync(session);
            await _dbContext.SaveChangesAsync();

            _currentSessionId = session.Id;
            _configurationService.SetValue("LastActiveSessionId", session.Id.ToString());

            _diagnostics.LogInformation($"Created new session: {sessionName} (ID: {session.Id})");
            CurrentSessionChanged?.Invoke(this, session);

            return session;
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to create new session.", ex);
            throw;
        }
    }

    public async Task<Session?> GetCurrentSessionAsync()
    {
        if (_currentSessionId == null)
            return null;

        try
        {
            return await _dbContext.Sessions.FindAsync(_currentSessionId.Value);
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to get current session.", ex);
            return null;
        }
    }

    public async Task<Session?> GetSessionByIdAsync(Guid id)
    {
        try
        {
            return await _dbContext.Sessions.FindAsync(id);
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to get session by ID: {id}", ex);
            return null;
        }
    }

    public async Task<IReadOnlyList<Session>> GetAllSessionsAsync()
    {
        try
        {
            return await _dbContext.Sessions
                .OrderByDescending(s => s.StartedAt)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to get all sessions.", ex);
            return Array.Empty<Session>();
        }
    }

    public async Task<Session?> GetLastActiveSessionAsync()
    {
        try
        {
            return await _dbContext.Sessions
                .OrderByDescending(s => s.StartedAt)
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to get last active session.", ex);
            return null;
        }
    }

    public async Task SetCurrentSessionAsync(Guid sessionId)
    {
        try
        {
            var session = await _dbContext.Sessions.FindAsync(sessionId);
            if (session == null)
            {
                _diagnostics.LogWarning($"Session {sessionId} not found.");
                return;
            }

            // Mark all sessions as inactive in a single query
            await _dbContext.Database.ExecuteSqlAsync($"UPDATE Sessions SET IsActive = 0 WHERE IsActive = 1");

            // Mark target session as active
            session.IsActive = true;
            await _dbContext.SaveChangesAsync();

            _currentSessionId = sessionId;
            _configurationService.SetValue("LastActiveSessionId", sessionId.ToString());

            _diagnostics.LogInformation($"Switched to session: {session.Name} (ID: {sessionId})");
            CurrentSessionChanged?.Invoke(this, session);
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to set current session to {sessionId}.", ex);
        }
    }

    public async Task EndCurrentSessionAsync()
    {
        if (_currentSessionId == null)
            return;

        try
        {
            var session = await _dbContext.Sessions.FindAsync(_currentSessionId.Value);
            if (session != null)
            {
                session.EndedAt = DateTime.UtcNow;
                session.IsActive = false;
                await _dbContext.SaveChangesAsync();

                _diagnostics.LogInformation($"Ended session: {session.Name} (ID: {session.Id})");
            }

            _currentSessionId = null;
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to end current session.", ex);
        }
    }

    public async Task<Session> GetOrCreateCurrentSessionAsync()
    {
        try
        {
            // First, check if we have a current session ID in memory
            if (_currentSessionId != null)
            {
                var current = await GetCurrentSessionAsync();
                if (current != null)
                    return current;
            }

            // Try to load the last active session from configuration
            var lastActiveIdStr = _configurationService.GetValue<string>("LastActiveSessionId", string.Empty);
            if (Guid.TryParse(lastActiveIdStr, out var lastActiveId))
            {
                var lastSession = await GetSessionByIdAsync(lastActiveId);
                if (lastSession != null)
                {
                    _currentSessionId = lastActiveId;
                    _diagnostics.LogInformation($"Resumed session: {lastSession.Name} (ID: {lastActiveId})");
                    CurrentSessionChanged?.Invoke(this, lastSession);
                    return lastSession;
                }
            }

            // Check if the Default Session exists (from migration)
            var defaultSession = await _dbContext.Sessions
                .FirstOrDefaultAsync(s => s.Name == "Default Session");
            
            if (defaultSession != null)
            {
                _currentSessionId = defaultSession.Id;
                _configurationService.SetValue("LastActiveSessionId", defaultSession.Id.ToString());
                _diagnostics.LogInformation($"Resumed Default Session (ID: {defaultSession.Id})");
                CurrentSessionChanged?.Invoke(this, defaultSession);
                return defaultSession;
            }

            // No valid session found - for brand new users, return null behavior
            // The app should handle this by requiring the user to create their first session
            _diagnostics.LogInformation("No existing session found. User must create first session.");
            throw new InvalidOperationException("No session available. User must create a new session.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to get or create current session.", ex);
            throw;
        }
    }

    public async Task<bool> SessionHasHistoryAsync(Guid sessionId)
    {
        try
        {
            return await _dbContext.HistoryEntries.AnyAsync(h => h.SessionId == sessionId);
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to check if session {sessionId} has history.", ex);
            return false;
        }
    }

    public async Task DeleteSessionAsync(Guid sessionId)
    {
        try
        {
            var session = await _dbContext.Sessions.FindAsync(sessionId);
            if (session != null)
            {
                _dbContext.Sessions.Remove(session);
                await _dbContext.SaveChangesAsync();
                _diagnostics.LogInformation($"Deleted session: {session.Name} (ID: {sessionId})");
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to delete session {sessionId}.", ex);
            throw;
        }
    }

    public async Task UpdateSessionNameAsync(Guid sessionId, string newName)
    {
        try
        {
            var session = await _dbContext.Sessions.FindAsync(sessionId);
            if (session != null)
            {
                session.Name = newName;
                await _dbContext.SaveChangesAsync();
                _diagnostics.LogInformation($"Updated session name to: {newName} (ID: {sessionId})");
                
                // If this is the current session, notify listeners
                if (_currentSessionId == sessionId)
                {
                    CurrentSessionChanged?.Invoke(this, session);
                }
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to update session name for {sessionId}.", ex);
            throw;
        }
    }
}
