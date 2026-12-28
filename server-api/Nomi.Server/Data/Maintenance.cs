using Microsoft.EntityFrameworkCore;

namespace Nomi.Server.Data;

/// Purge horaire de ce qui n'a plus de raison d'être gardé. Idempotente : plusieurs
/// instances peuvent la lancer en même temps sans effet de bord.
public class Maintenance(IServiceScopeFactory scopes, TimeProvider clock, ILogger<Maintenance> logger) : BackgroundService
{
    public static async Task<int> PurgeAsync(NomiDbContext db, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var purged = 0;
        purged += await db.RefreshTokens
            .Where(t => t.ExpiresAt < now.AddDays(-1) || t.RevokedAt < now.AddDays(-30))
            .ExecuteDeleteAsync(cancellationToken);
        purged += await db.EmailCodes
            .Where(c => c.ExpiresAt < now.AddDays(-1))
            .ExecuteDeleteAsync(cancellationToken);
        purged += await db.UsageEvents
            .Where(e => e.CreatedAt < now.AddDays(-35))
            .ExecuteDeleteAsync(cancellationToken);
        // Compteurs journaliers : 90 jours ; mensuels : 13 mois ; « fixed » : jamais.
        purged += await db.UsageCounters
            .Where(c => c.PeriodKey != "fixed" && (c.UpdatedAt < now.AddMonths(-13) || (c.PeriodKey.Length == 10 && c.UpdatedAt < now.AddDays(-90))))
            .ExecuteDeleteAsync(cancellationToken);
        return purged;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var purged = await PurgeAsync(scope.ServiceProvider.GetRequiredService<NomiDbContext>(), clock.GetUtcNow(), stoppingToken);
                if (purged > 0) logger.LogInformation("Maintenance : {Purged} lignes expirées supprimées", purged);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(e, "Maintenance interrompue, nouvel essai dans une heure");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
