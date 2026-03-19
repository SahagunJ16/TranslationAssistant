using Microsoft.EntityFrameworkCore;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public DbSet<HistoryEntry> HistoryEntries { get; set; } = null!;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HistoryEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.OriginalText).IsRequired();
            entity.Property(e => e.TranslatedText).IsRequired();
            entity.Property(e => e.Timestamp).IsRequired();
        });
        
        base.OnModelCreating(modelBuilder);
    }
}
