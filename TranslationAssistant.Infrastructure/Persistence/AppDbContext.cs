using Microsoft.EntityFrameworkCore;
using TranslationAssistant.Core.Models;

namespace TranslationAssistant.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public DbSet<Session> Sessions { get; set; } = null!;
    public DbSet<HistoryEntry> HistoryEntries { get; set; } = null!;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Session>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.StartedAt).IsRequired();
            entity.Property(e => e.IsActive).IsRequired();
        });

        modelBuilder.Entity<HistoryEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.SessionId).IsRequired();
            entity.Property(e => e.OriginalText).IsRequired();
            entity.Property(e => e.TranslatedText).IsRequired();
            entity.Property(e => e.Timestamp).IsRequired();

            entity.HasOne(e => e.Session)
                  .WithMany()
                  .HasForeignKey(e => e.SessionId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.SessionId);
        });
        
        base.OnModelCreating(modelBuilder);
    }
}
