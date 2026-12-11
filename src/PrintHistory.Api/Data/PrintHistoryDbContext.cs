using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Data;

public sealed class PrintHistoryDbContext(DbContextOptions<PrintHistoryDbContext> options) : DbContext(options)
{
    public DbSet<Printer> Printers => Set<Printer>();
    public DbSet<PrintJob> Jobs => Set<PrintJob>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<LabelThumbnail> Thumbnails => Set<LabelThumbnail>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every timestamp is stored as UTC in datetime2 and read back marked as UTC,
        // so JSON always carries a trailing Z.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        // Enums are stored by name: readable in SQL and safe against reordering.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Printer>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(Limits.PrinterName);
            e.HasIndex(p => p.Name).IsUnique();
        });

        modelBuilder.Entity<PrintJob>(e =>
        {
            e.ToTable("Jobs");
            e.Property(j => j.Station).HasMaxLength(Limits.Station);
            e.Property(j => j.ClientJobId).HasMaxLength(Limits.ClientJobId);
            e.Property(j => j.SourceName).HasMaxLength(Limits.SourceName);
            e.HasIndex(j => j.SubmittedAt).IsDescending();
            e.HasIndex(j => j.Status);
            // Idempotent ingest: one row per station and client id, when the client sends one.
            e.HasIndex(j => new { j.Station, j.ClientJobId })
                .IsUnique()
                .HasFilter("[ClientJobId] IS NOT NULL");
        });

        modelBuilder.Entity<Label>(e =>
        {
            e.Property(l => l.Carrier).HasMaxLength(Limits.Carrier);
            e.Property(l => l.Tracking).HasMaxLength(Limits.Tracking);
            e.Property(l => l.Error).HasMaxLength(Limits.Error);
            e.HasOne(l => l.Job).WithMany(j => j.Labels).HasForeignKey(l => l.JobId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Printer).WithMany(p => p.Labels).HasForeignKey(l => l.PrinterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(l => l.Thumbnail).WithOne().HasForeignKey<LabelThumbnail>(t => t.LabelId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(l => l.Tracking).HasFilter("[Tracking] IS NOT NULL");
            e.HasIndex(l => l.Carrier);
            e.HasIndex(l => new { l.PrinterId, l.Status });
        });

        modelBuilder.Entity<LabelThumbnail>(e =>
        {
            e.ToTable("LabelThumbnails");
            e.HasKey(t => t.LabelId);
        });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
