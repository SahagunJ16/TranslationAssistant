using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Application.Abstractions;

public interface IHistoryService
{
    Task SaveTranslationAsync(string originalText, string translatedText, string targetLanguage, string apiName);
    Task<IReadOnlyList<string>> GetRecentTranslationsAsync(int limit);
    Task<IReadOnlyList<HistoryEntry>> GetHistoryAsync(int skip, int take);

    /// <summary>
    /// Insert a new entry or update an existing one by ID.
    /// Used by the pipeline to track a single evolving caption without creating duplicate rows.
    /// </summary>
    Task<HistoryEntry> UpsertTranslationAsync(Guid id, string originalText, string translatedText, string targetLanguage, string apiName);

    /// <summary>
    /// Returns the most recently saved translation entry.
    /// </summary>
    Task<HistoryEntry?> GetLatestHistoryEntryAsync();

    /// <summary>
    /// Paginated search with optional text query and date range filters.
    /// Results are ordered by Timestamp DESC (newest first).
    /// </summary>
    Task<IReadOnlyList<HistoryEntry>> SearchHistoryAsync(string? query, DateTime? startDate, DateTime? endDate, int skip, int take);

    /// <summary>
    /// Returns the total count matching the given filters, for pagination math.
    /// </summary>
    Task<int> GetHistoryCountAsync(string? query, DateTime? startDate, DateTime? endDate);

    /// <summary>
    /// Deletes specific entries by their IDs. No automatic pruning.
    /// </summary>
    Task DeleteEntriesAsync(IEnumerable<Guid> ids);

    /// <summary>
    /// Deletes all history entries. Requires explicit user confirmation before calling.
    /// </summary>
    Task DeleteAllAsync();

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
