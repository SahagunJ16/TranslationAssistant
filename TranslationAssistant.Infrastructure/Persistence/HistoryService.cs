using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Infrastructure.Persistence;

public sealed class HistoryService : IHistoryService
{
    private readonly AppDbContext _dbContext;
    private readonly IDiagnosticsService _diagnostics;

    public event EventHandler<HistoryEntry>? HistoryEntryAdded;
    public event EventHandler<HistoryEntry>? HistoryEntryUpdated;

    public HistoryService(AppDbContext dbContext, IDiagnosticsService diagnostics)
    {
        _dbContext = dbContext;
        _diagnostics = diagnostics;
    }

    public async Task SaveTranslationAsync(Guid sessionId, string originalText, string translatedText, string targetLanguage, string apiName)
    {
        try
        {
            var entry = new HistoryEntry
            {
                SessionId = sessionId,
                OriginalText = originalText,
                TranslatedText = translatedText,
                TargetLanguage = targetLanguage,
                ApiName = apiName,
                Timestamp = DateTime.UtcNow
            };

            await _dbContext.HistoryEntries.AddAsync(entry);
            await _dbContext.SaveChangesAsync();

            HistoryEntryAdded?.Invoke(this, entry);
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to save translation to history.", ex);
        }
    }

    public async Task<HistoryEntry> UpsertTranslationAsync(Guid id, Guid sessionId, string originalText, string translatedText, string targetLanguage, string apiName)
    {
        try
        {
            var existing = await _dbContext.HistoryEntries.FindAsync(id);

            if (existing != null)
            {
                // Update existing provisional entry in place
                existing.SessionId = sessionId;
                existing.OriginalText = originalText;
                existing.TranslatedText = translatedText;
                existing.TargetLanguage = targetLanguage;
                existing.ApiName = apiName;
                existing.Timestamp = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                HistoryEntryUpdated?.Invoke(this, existing);
                return existing;
            }
            else
            {
                // Insert new entry with the specified ID
                var entry = new HistoryEntry
                {
                    Id = id,
                    SessionId = sessionId,
                    OriginalText = originalText,
                    TranslatedText = translatedText,
                    TargetLanguage = targetLanguage,
                    ApiName = apiName,
                    Timestamp = DateTime.UtcNow
                };

                await _dbContext.HistoryEntries.AddAsync(entry);
                await _dbContext.SaveChangesAsync();

                HistoryEntryAdded?.Invoke(this, entry);
                return entry;
            }
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to upsert translation to history.", ex);
            return null!;
        }
    }

    public async Task<IReadOnlyList<string>> GetRecentTranslationsAsync(Guid? sessionId, int limit)
    {
        try
        {
            var query = _dbContext.HistoryEntries.AsQueryable();
            
            if (sessionId.HasValue)
                query = query.Where(e => e.SessionId == sessionId.Value);

            var entries = await query
                .OrderByDescending(e => e.Timestamp)
                .Take(limit)
                .Select(e => e.TranslatedText)
                .ToListAsync();

            return entries;
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to retrieve recent translations from history.", ex);
            return Array.Empty<string>();
        }
    }

    public async Task<HistoryEntry?> GetLatestHistoryEntryAsync(Guid? sessionId = null)
    {
        try
        {
            var query = _dbContext.HistoryEntries.AsQueryable();
            
            if (sessionId.HasValue)
                query = query.Where(e => e.SessionId == sessionId.Value);

            return await query
                .OrderByDescending(e => e.Timestamp)
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to retrieve latest history entry.", ex);
            return null;
        }
    }

    public async Task<IReadOnlyList<HistoryEntry>> GetHistoryAsync(Guid? sessionId, int skip, int take)
    {
        try
        {
            var query = _dbContext.HistoryEntries.AsQueryable();
            
            if (sessionId.HasValue)
                query = query.Where(e => e.SessionId == sessionId.Value);

            return await query
                .OrderByDescending(e => e.Timestamp)
                .Skip(skip)
                .Take(take)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to retrieve history.", ex);
            return Array.Empty<HistoryEntry>();
        }
    }

    public async Task<IReadOnlyList<HistoryEntry>> SearchHistoryAsync(Guid? sessionId, string? query, DateTime? startDate, DateTime? endDate, int skip, int take)
    {
        try
        {
            var q = BuildFilteredQuery(sessionId, query, startDate, endDate);
            return await q
                .Skip(skip)
                .Take(take)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to search history.", ex);
            return Array.Empty<HistoryEntry>();
        }
    }

    public async Task<int> GetHistoryCountAsync(Guid? sessionId, string? query, DateTime? startDate, DateTime? endDate)
    {
        try
        {
            return await BuildFilteredQuery(sessionId, query, startDate, endDate).CountAsync();
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to count history entries.", ex);
            return 0;
        }
    }

    public async Task DeleteEntriesAsync(IEnumerable<Guid> ids)
    {
        try
        {
            var idSet = ids.ToHashSet();
            var entries = await _dbContext.HistoryEntries
                .Where(e => idSet.Contains(e.Id))
                .ToListAsync();

            _dbContext.HistoryEntries.RemoveRange(entries);
            await _dbContext.SaveChangesAsync();
            _diagnostics.LogInformation($"Deleted {entries.Count} history entries.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to delete history entries.", ex);
        }
    }

    public async Task DeleteAllAsync()
    {
        try
        {
            var count = await _dbContext.HistoryEntries.CountAsync();
            _dbContext.HistoryEntries.RemoveRange(_dbContext.HistoryEntries);
            await _dbContext.SaveChangesAsync();
            _diagnostics.LogInformation($"Deleted all {count} history entries.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to delete all history entries.", ex);
        }
    }

    public async Task DeleteHistoryBySessionAsync(Guid? sessionId)
    {
        try
        {
            if (sessionId == null)
            {
                // Delete all history
                await DeleteAllAsync();
                return;
            }

            var entries = await _dbContext.HistoryEntries
                .Where(e => e.SessionId == sessionId.Value)
                .ToListAsync();

            _dbContext.HistoryEntries.RemoveRange(entries);
            await _dbContext.SaveChangesAsync();
            _diagnostics.LogInformation($"Deleted {entries.Count} history entries for session {sessionId}.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError($"Failed to delete history for session {sessionId}.", ex);
        }
    }

    public async Task DeleteByDateRangeAsync(DateTime? startUtc, DateTime? endUtc)
    {
        try
        {
            var q = _dbContext.HistoryEntries.AsQueryable();

            if (startUtc.HasValue)
                q = q.Where(e => e.Timestamp >= startUtc.Value);

            if (endUtc.HasValue)
                q = q.Where(e => e.Timestamp <= endUtc.Value);

            var entries = await q.ToListAsync();
            _dbContext.HistoryEntries.RemoveRange(entries);
            await _dbContext.SaveChangesAsync();
            _diagnostics.LogInformation($"Deleted {entries.Count} history entries by date range.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to delete history entries by date range.", ex);
        }
    }

    public async Task ExportCsvAsync(IEnumerable<Guid>? ids, Stream outputStream)
    {
        try
        {
            List<HistoryEntry> entries;
            var idList = ids?.ToList();

            if (idList != null && idList.Count > 0)
            {
                var idSet = idList.ToHashSet();
                entries = await _dbContext.HistoryEntries
                    .Where(e => idSet.Contains(e.Id))
                    .OrderByDescending(e => e.Timestamp)
                    .ToListAsync();
            }
            else
            {
                entries = await _dbContext.HistoryEntries
                    .OrderByDescending(e => e.Timestamp)
                    .ToListAsync();
            }

            using var writer = new StreamWriter(outputStream, Encoding.UTF8, leaveOpen: true);
            await writer.WriteLineAsync("Timestamp,OriginalText,TranslatedText,TargetLanguage,ApiName");

            foreach (var entry in entries)
            {
                var timestamp = entry.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                var original = EscapeCsv(entry.OriginalText);
                var translated = EscapeCsv(entry.TranslatedText);
                var lang = EscapeCsv(entry.TargetLanguage);
                var api = EscapeCsv(entry.ApiName);
                await writer.WriteLineAsync($"{timestamp},{original},{translated},{lang},{api}");
            }

            await writer.FlushAsync();
            _diagnostics.LogInformation($"Exported {entries.Count} history entries to CSV.");
        }
        catch (Exception ex)
        {
            _diagnostics.LogError("Failed to export history to CSV.", ex);
        }
    }

    private IQueryable<HistoryEntry> BuildFilteredQuery(Guid? sessionId, string? query, DateTime? startDate, DateTime? endDate)
    {
        var q = _dbContext.HistoryEntries.AsQueryable();

        if (sessionId.HasValue)
        {
            q = q.Where(e => e.SessionId == sessionId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(e => EF.Functions.Like(e.OriginalText, $"%{term}%")
                           || EF.Functions.Like(e.TranslatedText, $"%{term}%"));
        }

        if (startDate.HasValue)
        {
            q = q.Where(e => e.Timestamp >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            q = q.Where(e => e.Timestamp <= endDate.Value);
        }

        return q.OrderByDescending(e => e.Timestamp);
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "\"\"";
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return $"\"{value}\"";
    }
}
