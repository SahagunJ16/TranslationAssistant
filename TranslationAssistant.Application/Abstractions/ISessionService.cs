using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Application.Abstractions;

public interface ISessionService
{
    /// <summary>
    /// Creates a new session with an auto-generated or custom name and sets it as the current active session.
    /// </summary>
    Task<Session> CreateNewSessionAsync(string? customName = null);

    /// <summary>
    /// Gets the currently active session. Returns null if no session is active.
    /// </summary>
    Task<Session?> GetCurrentSessionAsync();

    /// <summary>
    /// Retrieves a session by its unique identifier.
    /// </summary>
    Task<Session?> GetSessionByIdAsync(Guid id);

    /// <summary>
    /// Gets all sessions ordered by StartedAt descending.
    /// </summary>
    Task<IReadOnlyList<Session>> GetAllSessionsAsync();

    /// <summary>
    /// Retrieves the last active session from the database (highest StartedAt).
    /// </summary>
    Task<Session?> GetLastActiveSessionAsync();

    /// <summary>
    /// Sets the specified session as the current active session.
    /// </summary>
    Task SetCurrentSessionAsync(Guid sessionId);

    /// <summary>
    /// Ends the current session by setting EndedAt and IsActive = false.
    /// </summary>
    Task EndCurrentSessionAsync();

    /// <summary>
    /// Gets or resumes the current session. If no session exists, creates a new one.
    /// </summary>
    Task<Session> GetOrCreateCurrentSessionAsync();

    /// <summary>
    /// Checks if the specified session has any history entries.
    /// </summary>
    Task<bool> SessionHasHistoryAsync(Guid sessionId);

    /// <summary>
    /// Deletes a session and all its associated history entries.
    /// </summary>
    Task DeleteSessionAsync(Guid sessionId);

    /// <summary>
    /// Updates the name of an existing session.
    /// </summary>
    Task UpdateSessionNameAsync(Guid sessionId, string newName);

    /// <summary>
    /// The ID of the currently active session (in-memory cache).
    /// </summary>
    Guid? CurrentSessionId { get; }

    /// <summary>
    /// Raised when the current session changes.
    /// </summary>
    event EventHandler<Session>? CurrentSessionChanged;
}
