using Microsoft.EntityFrameworkCore;

namespace Nomi.Server.Data;

public enum PlanTier
{
    Free = 0,
    Pro = 1,
    Ultra = 2
}

public enum CodePurpose
{
    VerifyEmail = 0,
    ResetPassword = 1
}

public class User
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public PlanTier Plan { get; set; } = PlanTier.Free;
    /// Bêta gracieuse : Ultra offert jusqu'à cette date, sans paiement.
    public DateTimeOffset? BetaUltraUntil { get; set; }
    public string Locale { get; set; } = "fr";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }
    public DateTimeOffset? PasswordChangedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }

    public PlanTier EffectivePlan(DateTimeOffset now) =>
        BetaUltraUntil is { } until && until > now ? PlanTier.Ultra : Plan;
}

/// Une session = une famille de jetons de rafraîchissement. Chaque rotation
/// ajoute un jeton à la famille ; réutiliser un jeton déjà tourné révoque toute la famille.
public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid FamilyId { get; set; }
    public required string TokenHash { get; set; }
    public string? Device { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedById { get; set; }
}

/// Code à usage unique envoyé par email (vérification, réinitialisation).
public class EmailCode
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public CodePurpose Purpose { get; set; }
    public required string CodeHash { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public class BetaInvite
{
    public Guid Id { get; set; }
    public required string CodeHash { get; set; }
    public int MaxUses { get; set; }
    public int Uses { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

/// Compteur de consommation par usage et par période.
/// PeriodKey : jour « 2026-12-21 », mois « 2026-12 » ou « fixed » selon l'unité du quota.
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

/// Trace d'un incrément accepté, pour rejouer la même réponse quand l'app renvoie
/// la même clé d'idempotence après une coupure réseau.
public class UsageEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string Meter { get; set; }
    public required string PeriodKey { get; set; }
    public int Amount { get; set; }
    public long ResultCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class NomiDbContext(DbContextOptions<NomiDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<EmailCode> EmailCodes => Set<EmailCode>();
    public DbSet<BetaInvite> BetaInvites => Set<BetaInvite>();
    public DbSet<UsageCounter> UsageCounters => Set<UsageCounter>();
    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(320);
            e.Property(u => u.PasswordHash).HasMaxLength(256);
            e.Property(u => u.Locale).HasMaxLength(16);
        });
        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => new { t.UserId, t.FamilyId });
            e.HasIndex(t => t.ExpiresAt);
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.Property(t => t.Device).HasMaxLength(120);
            e.HasOne(t => t.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<EmailCode>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.Purpose });
            e.HasIndex(c => c.ExpiresAt);
            e.Property(c => c.CodeHash).HasMaxLength(64);
            e.HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<BetaInvite>(e =>
        {
            e.HasIndex(i => i.CodeHash).IsUnique();
            e.Property(i => i.CodeHash).HasMaxLength(64);
        });
        modelBuilder.Entity<UsageCounter>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.Meter, c.PeriodKey }).IsUnique();
            e.Property(c => c.Meter).HasMaxLength(64);
            e.Property(c => c.PeriodKey).HasMaxLength(16);
            e.HasOne(c => c.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<UsageEvent>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => x.CreatedAt);
            e.Property(x => x.IdempotencyKey).HasMaxLength(64);
            e.Property(x => x.Meter).HasMaxLength(64);
            e.Property(x => x.PeriodKey).HasMaxLength(16);
            e.HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.Cascade);
        });
    }
}
