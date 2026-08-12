using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Application.Abstractions;

public interface IHistoryService
{
    Task SaveTranslationAsync(Guid sessionId, string originalText, string translatedText, string targetLanguage, string apiName);
    Task<IReadOnlyList<string>> GetRecentTranslationsAsync(Guid? sessionId, int limit);
    Task<IReadOnlyList<HistoryEntry>> GetHistoryAsync(Guid? sessionId, int skip, int take);

    /// <summary>
    /// Insert a new entry or update an existing one by ID.
    /// Used by the pipeline to track a single evolving caption without creating duplicate rows.
    /// </summary>
    Task<HistoryEntry> UpsertTranslationAsync(Guid id, Guid sessionId, string originalText, string translatedText, string targetLanguage, string apiName);

    /// <summary>
    /// Returns the most recently saved translation entry, optionally filtered by session.
    /// </summary>
    Task<HistoryEntry?> GetLatestHistoryEntryAsync(Guid? sessionId = null);

    /// <summary>
    /// Paginated search with optional session, text query and date range filters.
    /// Results are ordered by Timestamp DESC (newest first).
    /// </summary>
    Task<IReadOnlyList<HistoryEntry>> SearchHistoryAsync(Guid? sessionId, string? query, DateTime? startDate, DateTime? endDate, int skip, int take);

    /// <summary>
    /// Returns the total count matching the given filters, for pagination math.
    /// </summary>
    Task<int> GetHistoryCountAsync(Guid? sessionId, string? query, DateTime? startDate, DateTime? endDate);

    /// <summary>
    /// Deletes specific entries by their IDs. No automatic pruning.
    /// </summary>
    Task DeleteEntriesAsync(IEnumerable<Guid> ids);

    /// <summary>
    /// Deletes all history entries. Requires explicit user confirmation before calling.
    /// </summary>
    Task DeleteAllAsync();

    /// <summary>
    /// Deletes all history entries for a specific session. If sessionId is null, deletes all entries.
    /// </summary>
    Task DeleteHistoryBySessionAsync(Guid? sessionId);

    /// <summary>
    /// Deletes entries within the given UTC date range.
    /// Null startUtc means "from the beginning"; null endUtc means "up to now".
    /// </summary>
    Task DeleteByDateRangeAsync(DateTime? startUtc, DateTime? endUtc);

    /// <summary>
    /// Writes matching entries as CSV to the provided stream.
    /// If ids is null or empty, exports all entries.
    /// </summary>
    Task ExportCsvAsync(IEnumerable<Guid>? ids, Stream outputStream);

    /// <summary>
    /// Raised after a new history entry is inserted.
    /// </summary>
    event EventHandler<HistoryEntry> HistoryEntryAdded;

    /// <summary>
    /// Raised after an existing history entry is updated in place.
    /// </summary>
    event EventHandler<HistoryEntry> HistoryEntryUpdated;
}
