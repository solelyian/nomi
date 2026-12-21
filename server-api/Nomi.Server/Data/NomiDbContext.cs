using Microsoft.EntityFrameworkCore;

namespace Nomi.Server.Data;

public enum PlanTier
{
    Free = 0,
    Pro = 1,
    Ultra = 2
}

public class User
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public PlanTier Plan { get; set; } = PlanTier.Free;
    /// Gracieuse bêta : Ultra offert jusqu'à cette date, sans paiement.
    public DateTimeOffset? BetaUltraUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
}

public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedById { get; set; }
}

/// Compteur de consommation par usage et par période.
/// PeriodKey : jour « 2026-12-21 » ou mois « 2026-12 » selon l'unité du quota.
public class UsageCounter
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public required string Meter { get; set; }
    public required string PeriodKey { get; set; }
    public long Count { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class NomiDbContext(DbContextOptions<NomiDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UsageCounter> UsageCounters => Set<UsageCounter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(320);
        });
        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.UserId);
        });
        modelBuilder.Entity<UsageCounter>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.Meter, c.PeriodKey }).IsUnique();
        });
    }
}
