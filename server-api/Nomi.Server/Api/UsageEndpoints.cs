using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Nomi.Server.Auth;
using Nomi.Server.Data;
using Nomi.Server.Quotas;

namespace Nomi.Server.Api;

public static class UsageEndpoints
{
    public static void MapUsage(this RouteGroupBuilder v1)
    {
        var group = v1.MapGroup("").RequireAuthorization().RequireRateLimiting("user").WithTags("Usage");
        group.MapGet("/entitlements", Entitlements);
        group.MapGet("/usage", Usage);
        group.MapPost("/usage", Increment).AddOpenApiOperationTransformer((operation, _, _) =>
        {
            foreach (var parameter in operation.Parameters ?? [])
                if (parameter is OpenApiParameter { Name: "Idempotency-Key" } header) header.Required = true;
            return Task.CompletedTask;
        });
    }

    private static async Task<IResult> Entitlements(ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == principal.UserId());
        if (user is null) return Problems.Unauthorized();
        var now = clock.GetUtcNow();
        var tier = user.EffectivePlan(now);
        var meters = PlanQuotas.Meters.Select(m => new EntitlementMeter(
            m.Name, PlanQuotas.Limit(tier, m), m.Period.ToString().ToLowerInvariant(), PlanQuotas.PeriodKey(m, now)));
        return Results.Ok(new EntitlementsResponse(tier.ToString().ToLowerInvariant(), now.ToUnixTimeSeconds(), meters.ToArray()));
    }

    private static async Task<IResult> Usage(ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var userId = principal.UserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return Problems.Unauthorized();
        var now = clock.GetUtcNow();
        var tier = user.EffectivePlan(now);
        var keys = PlanQuotas.Meters.Select(m => m.Name + "|" + PlanQuotas.PeriodKey(m, now)).ToArray();
        var counters = await db.UsageCounters.AsNoTracking()
            .Where(c => c.UserId == userId && keys.Contains(c.Meter + "|" + c.PeriodKey))
            .ToDictionaryAsync(c => c.Meter, c => c.Count);
        return Results.Ok(PlanQuotas.Meters.Select(m => new UsageMeterState(
            m.Name, PlanQuotas.Limit(tier, m), counters.GetValueOrDefault(m.Name), PlanQuotas.PeriodKey(m, now))).ToArray());
    }

    /// Incrément atomique : un seul UPSERT conditionnel, sans lecture préalable,
    /// donc deux requêtes simultanées ne peuvent pas dépasser le quota ensemble.
    /// Les quotas « fixed » (routines) acceptent un montant négatif à la suppression.
    private static async Task<IResult> Increment(UsageIncrement request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var userId = principal.UserId();
        var meter = PlanQuotas.Find(request.Meter ?? "");
        if (meter is null) return Problems.Error(StatusCodes.Status400BadRequest, "invalid_meter", "Compteur inconnu.");
        var amount = request.Amount;
        if (amount is 0 or > 1000 or < -1000 || (amount < 0 && meter.Period != PlanQuotas.Period.Fixed))
            return Problems.Invalid("amount", "Montant invalide.");
        var key = idempotencyKey ?? "";
        if (!Input.IdempotencyKey().IsMatch(key))
            return Problems.Invalid("Idempotency-Key", "8 à 64 caractères parmi A-Z, a-z, 0-9, - et _.");

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return Problems.Unauthorized();
        // La consommation de quotas exige une adresse vérifiée : sans elle, des
        // comptes jetables sur des boîtes inventées contourneraient le modèle freemium.
        if (user.EmailVerifiedAt is null)
            return Problems.Error(StatusCodes.Status403Forbidden, "email_unverified", "Vérifiez votre adresse e-mail avant d'utiliser Nomi — le code a été envoyé à l'inscription, renvoyable depuis l'application.");
        var now = clock.GetUtcNow();
        var tier = user.EffectivePlan(now);
        var limit = PlanQuotas.Limit(tier, meter);
        var periodKey = PlanQuotas.PeriodKey(meter, now);

        await using var transaction = await db.Database.BeginTransactionAsync();
        {
            var inserted = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "UsageEvents" ("Id", "UserId", "IdempotencyKey", "Meter", "PeriodKey", "Amount", "ResultCount", "CreatedAt")
                VALUES ({Guid.NewGuid()}, {userId}, {key}, {meter.Name}, {periodKey}, {amount}, 0, {now})
                ON CONFLICT ("UserId", "IdempotencyKey") DO NOTHING
                """);
            if (inserted == 0)
            {
                await transaction.RollbackAsync();
                var previous = await db.UsageEvents.AsNoTracking().FirstAsync(e => e.UserId == userId && e.IdempotencyKey == key);
                if (previous.Meter != meter.Name || previous.Amount != amount)
                    return Problems.Error(StatusCodes.Status422UnprocessableEntity, "idempotency_mismatch", "Cette clé a déjà servi pour une autre demande.");
                return Results.Ok(new UsageMeterState(previous.Meter, limit, previous.ResultCount, previous.PeriodKey));
            }
        }

        var ceiling = amount > 0 && limit is { } max ? max : long.MaxValue;
        // ToListAsync sans composition : PostgreSQL refuse un INSERT … RETURNING en sous-requête.
        var counted = amount > ceiling ? [] : await db.Database.SqlQuery<long>($"""
            INSERT INTO "UsageCounters" ("Id", "UserId", "Meter", "PeriodKey", "Count", "UpdatedAt")
            VALUES ({Guid.NewGuid()}, {userId}, {meter.Name}, {periodKey}, GREATEST({amount}, 0), {now})
            ON CONFLICT ("UserId", "Meter", "PeriodKey") DO UPDATE
            SET "Count" = GREATEST("UsageCounters"."Count" + {amount}, 0), "UpdatedAt" = {now}
            WHERE "UsageCounters"."Count" + {amount} <= {ceiling}
            RETURNING "Count" AS "Value"
            """).ToListAsync();

        if (counted is not [var result])
        {
            await transaction.RollbackAsync();
            var current = await db.UsageCounters.AsNoTracking()
                .Where(c => c.UserId == userId && c.Meter == meter.Name && c.PeriodKey == periodKey)
                .Select(c => c.Count).FirstOrDefaultAsync();
            return Problems.Error(StatusCodes.Status409Conflict, "quota_exceeded", "Quota atteint pour ce forfait.", new Dictionary<string, object?>
            {
                ["meter"] = meter.Name,
                ["limit"] = limit,
                ["current"] = current,
                ["plan"] = tier.ToString().ToLowerInvariant(),
            });
        }

        await db.UsageEvents.Where(e => e.UserId == userId && e.IdempotencyKey == key)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ResultCount, result));
        await transaction.CommitAsync();
        return Results.Ok(new UsageMeterState(meter.Name, limit, result, periodKey));
    }
}

public record EntitlementMeter(string Name, long? Limit, string Period, string PeriodKey);
public record EntitlementsResponse(string Plan, long ServerTime, EntitlementMeter[] Meters);
public record UsageIncrement(string Meter, int Amount);
public record UsageMeterState(string Meter, long? Limit, long Current, string PeriodKey);
