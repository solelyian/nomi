using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Nomi.Server.Auth;
using Nomi.Server.Data;

namespace Nomi.Server.Api;

/// Compte, sessions et droits RGPD (accès, portabilité, effacement).
public static class AccountEndpoints
{
    public static void MapAccount(this RouteGroupBuilder v1)
    {
        var account = v1.MapGroup("/account").RequireAuthorization().RequireRateLimiting("user").WithTags("Account");
        account.MapGet("", Get);
        account.MapPatch("", Update);
        account.MapPost("/password", ChangePassword).RequireRateLimiting("auth");
        account.MapGet("/sessions", Sessions);
        account.MapDelete("/sessions/{id:guid}", RevokeSession);
        account.MapGet("/export", Export);
        account.MapPost("/deletion", Delete).RequireRateLimiting("auth");
    }

    private static async Task<IResult> Get(ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == principal.UserId());
        return user is null ? Problems.Unauthorized() : Results.Ok(View(user, clock.GetUtcNow()));
    }

    private static async Task<IResult> Update(AccountUpdate request, ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var user = await db.Users.FindAsync(principal.UserId());
        if (user is null) return Problems.Unauthorized();
        if (request.Locale is not null)
        {
            if (!Input.ValidLocale(request.Locale)) return Problems.Invalid("locale", "Langue invalide.");
            user.Locale = request.Locale;
        }
        await db.SaveChangesAsync();
        return Results.Ok(View(user, clock.GetUtcNow()));
    }

    /// Les autres sessions sont fermées ; celle qui fait la demande reste ouverte.
    private static async Task<IResult> ChangePassword(PasswordChange request, ClaimsPrincipal principal, NomiDbContext db, TokenService tokens, TimeProvider clock)
    {
        var user = await db.Users.FindAsync(principal.UserId());
        if (user is null) return Problems.Unauthorized();
        if (!PasswordHasher.Verify(request.CurrentPassword ?? "", user.PasswordHash)) return Problems.Unauthorized("invalid_credentials");
        if (Input.CheckPassword(request.NewPassword, "newPassword") is { } weak) return weak;
        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.PasswordChangedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
        await tokens.RevokeAllAsync(user.Id, except: principal.SessionId());
        return Results.NoContent();
    }

    private static async Task<IResult> Sessions(ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var userId = principal.UserId();
        var now = clock.GetUtcNow();
        var tokens = await db.RefreshTokens.AsNoTracking().Where(t => t.UserId == userId).ToListAsync();
        var current = principal.SessionId();
        var sessions = tokens.GroupBy(t => t.FamilyId)
            .Where(g => g.Any(t => t.RevokedAt == null && t.ExpiresAt > now))
            .Select(g =>
            {
                var latest = g.MaxBy(t => t.CreatedAt)!;
                return new SessionView(g.Key, latest.Device, g.Min(t => t.CreatedAt), latest.CreatedAt, g.Key == current);
            })
            .OrderByDescending(s => s.LastActiveAt)
            .ToArray();
        return Results.Ok(sessions);
    }

    private static async Task<IResult> RevokeSession(Guid id, ClaimsPrincipal principal, TokenService tokens) =>
        await tokens.RevokeFamilyAsync(principal.UserId(), id) == 0
            ? Problems.Error(StatusCodes.Status404NotFound, "session_not_found", "Session introuvable ou déjà fermée.")
            : Results.NoContent();

    /// Tout ce que le serveur sait du compte. Il ne détient aucun contenu : ni tâche,
    /// ni conversation, ni document — ceux-ci restent sur l'appareil.
    private static async Task<IResult> Export(ClaimsPrincipal principal, NomiDbContext db, TimeProvider clock)
    {
        var userId = principal.UserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return Problems.Unauthorized();
        var now = clock.GetUtcNow();
        var export = new
        {
            exportedAt = now,
            account = View(user, now),
            security = new { user.EmailVerifiedAt, user.PasswordChangedAt },
            sessions = await db.RefreshTokens.AsNoTracking().Where(t => t.UserId == userId)
                .OrderBy(t => t.CreatedAt)
                .Select(t => new { session = t.FamilyId, t.Device, t.CreatedAt, t.ExpiresAt, t.RevokedAt })
                .ToListAsync(),
            usage = await db.UsageCounters.AsNoTracking().Where(c => c.UserId == userId)
                .OrderBy(c => c.PeriodKey).ThenBy(c => c.Meter)
                .Select(c => new { c.Meter, c.PeriodKey, c.Count, c.UpdatedAt })
                .ToListAsync(),
            usageEvents = await db.UsageEvents.AsNoTracking().Where(e => e.UserId == userId)
                .OrderBy(e => e.CreatedAt)
                .Select(e => new { e.Meter, e.PeriodKey, e.Amount, e.CreatedAt })
                .ToListAsync(),
        };
        return Results.Json(export, contentType: "application/json", statusCode: 200);
    }

    /// Effacement définitif : le compte et toutes ses lignes partent en cascade.
    private static async Task<IResult> Delete(AccountDeletion request, ClaimsPrincipal principal, NomiDbContext db)
    {
        var user = await db.Users.FindAsync(principal.UserId());
        if (user is null) return Problems.Unauthorized();
        if (!PasswordHasher.Verify(request.Password ?? "", user.PasswordHash)) return Problems.Unauthorized("invalid_credentials");
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static AccountView View(User user, DateTimeOffset now) => new(
        user.Id, user.Email, user.EmailVerifiedAt is not null, user.Locale,
        user.EffectivePlan(now).ToString().ToLowerInvariant(), user.BetaUltraUntil, user.CreatedAt);
}

public record AccountView(Guid Id, string Email, bool EmailVerified, string Locale, string Plan, DateTimeOffset? BetaUltraUntil, DateTimeOffset CreatedAt);
public record AccountUpdate(string? Locale);
public record PasswordChange(string CurrentPassword, string NewPassword);
public record AccountDeletion(string Password);
public record SessionView(Guid Id, string? Device, DateTimeOffset CreatedAt, DateTimeOffset LastActiveAt, bool Current);
