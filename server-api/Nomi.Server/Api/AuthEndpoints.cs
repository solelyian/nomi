using Microsoft.EntityFrameworkCore;
using Nomi.Server.Auth;
using Nomi.Server.Data;
using Npgsql;

namespace Nomi.Server.Api;

public static class AuthEndpoints
{
    // Vérification factice quand le compte n'existe pas : même durée de réponse.
    private static readonly Lazy<string> DummyHash = new(() => PasswordHasher.Hash(Guid.NewGuid().ToString()));

    /// Verrouillage par compte après dix échecs consécutifs (quinze minutes) —
    /// complément du rate limiting par IP, qui ne voit pas un attaquant distribué
    /// ciblant un seul compte. Process-local : redémarrer le serveur l'oublie,
    /// ce qui ne peut que retarder un attaquant, jamais verrouiller un utilisateur
    /// au-delà de la fenêtre.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Failures, DateTimeOffset LockedUntil)> LoginFailures = new();
    private const int MaxLoginFailures = 10;
    private static readonly TimeSpan LoginLockout = TimeSpan.FromMinutes(15);

    public static void MapAuth(this RouteGroupBuilder v1)
    {
        var auth = v1.MapGroup("/auth").RequireRateLimiting("auth").WithTags("Auth");
        auth.MapPost("/register", Register);
        auth.MapPost("/login", Login);
        auth.MapPost("/refresh", Refresh);
        auth.MapPost("/password/forgot", Forgot);
        auth.MapPost("/password/reset", Reset);

        var signedIn = auth.MapGroup("").RequireAuthorization();
        signedIn.MapPost("/logout", Logout);
        signedIn.MapPost("/email/verify", VerifyEmail);
        signedIn.MapPost("/email/resend", ResendVerification);
    }

    private static async Task<IResult> Register(RegisterRequest request, HttpContext context, NomiDbContext db, TokenService tokens, EmailCodes codes, TimeProvider clock)
    {
        var email = Input.Email(request.Email);
        if (!Input.ValidEmail(email)) return Problems.Invalid("email", "Adresse invalide.");
        if (Input.CheckPassword(request.Password) is { } weak) return weak;
        var locale = request.Locale ?? "fr";
        if (!Input.ValidLocale(locale)) return Problems.Invalid("locale", "Langue invalide.");
        if (await db.Users.AnyAsync(u => u.Email == email)) return EmailTaken();

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync();
        DateTimeOffset? betaUntil = null;
        if (!string.IsNullOrWhiteSpace(request.BetaInviteCode))
        {
            var hash = Codes.Hash("invite", request.BetaInviteCode);
            var claimed = await db.BetaInvites
                .Where(i => i.CodeHash == hash && i.Uses < i.MaxUses && i.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Uses, i => i.Uses + 1));
            if (claimed == 0) return Problems.Error(StatusCodes.Status400BadRequest, "invalid_invite", "Code d'invitation invalide ou épuisé.");
            betaUntil = now.AddMonths(6);
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Locale = locale,
            BetaUltraUntil = betaUntil,
            CreatedAt = now,
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return EmailTaken();
        }
        var pair = (await tokens.IssueAsync(user, Input.Device(context)))!;
        await transaction.CommitAsync();
        await codes.IssueAsync(user, CodePurpose.VerifyEmail);
        return Results.Created("/v1/account", Response(pair, user, now));
    }

    private static async Task<IResult> Login(LoginRequest request, HttpContext context, NomiDbContext db, TokenService tokens, TimeProvider clock)
    {
        var email = Input.Email(request.Email);
        var now = clock.GetUtcNow();
        if (LoginFailures.TryGetValue(email, out var state) && state.LockedUntil > now)
            return Problems.Error(StatusCodes.Status429TooManyRequests, "login_locked", "Trop de tentatives sur ce compte — réessayez dans quelques minutes ou réinitialisez le mot de passe.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        var valid = PasswordHasher.Verify(request.Password ?? "", user?.PasswordHash ?? DummyHash.Value);
        if (user is null || !valid || user.DisabledAt is not null)
        {
            if (user is not null)
            {
                var failures = (LoginFailures.TryGetValue(email, out var previous) ? previous.Failures : 0) + 1;
                LoginFailures[email] = (failures, failures >= MaxLoginFailures ? now + LoginLockout : DateTimeOffset.MinValue);
            }
            return Problems.Unauthorized("invalid_credentials");
        }
        LoginFailures.TryRemove(email, out _);
        var pair = await tokens.IssueAsync(user, Input.Device(context), expectedPasswordHash: user.PasswordHash);
        if (pair is null) return Problems.Unauthorized("invalid_credentials");
        return Results.Ok(Response(pair, user, clock.GetUtcNow()));
    }

    private static async Task<IResult> Refresh(RefreshRequest request, HttpContext context, TokenService tokens, TimeProvider clock)
    {
        if (string.IsNullOrEmpty(request.RefreshToken)) return Problems.Unauthorized("invalid_refresh_token");
        var outcome = await tokens.RotateAsync(request.RefreshToken, Input.Device(context));
        if (outcome is not { Tokens: { } pair, User: { } user }) return Problems.Unauthorized(outcome.Reused ? "refresh_token_reused" : "invalid_refresh_token");
        return Results.Ok(Response(pair, user, clock.GetUtcNow()));
    }

    private static async Task<IResult> Logout(System.Security.Claims.ClaimsPrincipal principal, TokenService tokens)
    {
        if (principal.SessionId() is { } session) await tokens.RevokeFamilyAsync(principal.UserId(), session);
        return Results.NoContent();
    }

    private static async Task<IResult> VerifyEmail(CodeRequest request, System.Security.Claims.ClaimsPrincipal principal, NomiDbContext db, EmailCodes codes, TimeProvider clock)
    {
        var user = await db.Users.FindAsync(principal.UserId());
        if (user is null) return Problems.Unauthorized();
        if (user.EmailVerifiedAt is not null) return Results.NoContent();
        if (!await codes.ConsumeAsync(user, CodePurpose.VerifyEmail, request.Code ?? "")) return InvalidCode();
        user.EmailVerifiedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> ResendVerification(System.Security.Claims.ClaimsPrincipal principal, NomiDbContext db, EmailCodes codes)
    {
        var user = await db.Users.FindAsync(principal.UserId());
        if (user is null) return Problems.Unauthorized();
        if (user.EmailVerifiedAt is null) await codes.IssueAsync(user, CodePurpose.VerifyEmail);
        return Results.Accepted();
    }

    /// Toujours 202, tout de suite : la recherche du compte, l'écriture du code et l'envoi
    /// se font après la réponse, donc ni son contenu ni sa durée ne révèlent si l'adresse a un compte.
    private static IResult Forgot(ForgotRequest request, IServiceScopeFactory scopes, ILoggerFactory loggers)
    {
        var email = Input.Email(request.Email);
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<NomiDbContext>();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email && u.DisabledAt == null);
                if (user is not null) await scope.ServiceProvider.GetRequiredService<EmailCodes>().IssueAsync(user, CodePurpose.ResetPassword);
            }
            catch (Exception e)
            {
                loggers.CreateLogger("Nomi.Server.Auth").LogError(e, "Code de réinitialisation non émis");
            }
        });
        return Results.Accepted();
    }

    private static async Task<IResult> Reset(ResetRequest request, NomiDbContext db, EmailCodes codes, TokenService tokens, TimeProvider clock)
    {
        if (Input.CheckPassword(request.NewPassword, "newPassword") is { } weak) return weak;
        var email = Input.Email(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email && u.DisabledAt == null);
        if (user is null || !await codes.ConsumeAsync(user, CodePurpose.ResetPassword, request.Code ?? "")) return InvalidCode();
        var now = clock.GetUtcNow();
        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.PasswordChangedAt = now;
        user.EmailVerifiedAt ??= now;
        await db.SaveChangesAsync();
        await tokens.RevokeAllAsync(user.Id);
        return Results.NoContent();
    }

    private static IResult EmailTaken() => Problems.Error(StatusCodes.Status409Conflict, "email_taken", "Cette adresse a déjà un compte.");

    private static IResult InvalidCode() => Problems.Error(StatusCodes.Status400BadRequest, "invalid_code", "Code invalide ou expiré.");

    private static AuthResponse Response(TokenPair pair, User user, DateTimeOffset now) =>
        new(pair.AccessToken, pair.RefreshToken, pair.ExpiresIn, user.EffectivePlan(now).ToString().ToLowerInvariant());
}

public record RegisterRequest(string Email, string Password, string? Locale, string? BetaInviteCode);
public record LoginRequest(string Email, string Password);
public record RefreshRequest(string RefreshToken);
public record CodeRequest(string Code);
public record ForgotRequest(string Email);
public record ResetRequest(string Email, string Code, string NewPassword);
public record AuthResponse(string AccessToken, string RefreshToken, int ExpiresIn, string Plan);
