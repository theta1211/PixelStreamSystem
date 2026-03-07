using Microsoft.EntityFrameworkCore;
using SharedModels.Models;

namespace SharedModels.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Server>  Servers  => Set<Server>();
    public DbSet<Content> Contents => Set<Content>();
    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Server ──────────────────────────────────────────
        modelBuilder.Entity<Server>(e =>
        {
            e.HasKey(s => s.Id);
            e.HasIndex(s => s.LastHeartbeat);
            e.HasIndex(s => new { s.IsEnabled, s.ActiveSessions });

            e.HasMany(s => s.Sessions)
             .WithOne(ses => ses.Server)
             .HasForeignKey(ses => ses.ServerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Content ─────────────────────────────────────────
        modelBuilder.Entity<Content>(e =>
        {
            e.HasKey(c => c.Id);

            e.HasMany(c => c.Sessions)
             .WithOne(ses => ses.Content)
             .HasForeignKey(ses => ses.ContentId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Session ─────────────────────────────────────────
        modelBuilder.Entity<Session>(e =>
        {
            e.HasKey(s => s.Id);
            e.HasIndex(s => new { s.ServerId, s.Status });
            e.HasIndex(s => s.ContentId);

            e.Property(s => s.Status)
             .HasMaxLength(20)
             .HasDefaultValue(SessionStatus.Starting);
        });
    }
}
