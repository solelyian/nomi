using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Nomi.Server.Auth;
using Nomi.Server.Data;
using Nomi.Server.Quotas;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();

// Base de données — PostgreSQL en production, variable de substitution pour les tests.
var connectionString = builder.Configuration.GetConnectionString("NomiDb");
var useSqlite = builder.Configuration.GetValue<bool>("UseSqliteForTests");
// Chemin fixé une fois pour toutes — il ne doit pas être recalculé par contexte.
var sqliteTestPath = builder.Configuration["SqliteTestPath"] ?? Path.Combine(Path.GetTempPath(), $"nomi-test-{Guid.NewGuid():N}.db");
builder.Services.AddDbContext<NomiDbContext>(options =>
{
    if (useSqlite)
    {
        options.UseSqlite($"DataSource={sqliteTestPath}");
    }
    else
    {
        if (string.IsNullOrEmpty(connectionString))
            throw new InvalidOperationException("ConnectionStrings:NomiDb manquant.");
        options.UseNpgsql(connectionString);
    }
});

builder.Services.AddScoped<TokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        using var scope = builder.Services.BuildServiceProvider().CreateScope();
        options.TokenValidationParameters = scope.ServiceProvider.GetRequiredService<TokenService>().ValidationParameters();
    });
builder.Services.AddAuthorization();

// Rate limiting — anti force brute sur l'auth, anti abus sur l'usage.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.AddPolicy("usage", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 240,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

builder.Services.AddHealthChecks().AddDbContextCheck<NomiDbContext>();

var app = builder.Build();

// En-têtes de sécurité — API JSON, pas de contenu.
app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("Referrer-Policy", "no-referrer");
    await next();
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Migrations automatiques au démarrage (PostgreSQL) / création (SQLite tests).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NomiDbContext>();
    if (useSqlite)
    {
        db.Database.EnsureCreated();
    }
    else
    {
        db.Database.Migrate();
    }
}

app.MapHealthChecks("/healthz");
app.MapHealthChecks("/readyz");

// ─── Auth ────────────────────────────────────────────────────────────────

var auth = app.MapGroup("/auth").RequireRateLimiting("auth");

auth.MapPost("/register", async (RegisterRequest request, NomiDbContext db, TokenService tokens) =>
{
    var email = request.Email.Trim().ToLowerInvariant();
    if (!new EmailAddressAttribute().IsValid(email))
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["email"] = ["Adresse invalide."] });
    if (request.Password.Length < 10)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["10 caractères minimum."] });
    if (await db.Users.AnyAsync(u => u.Email == email))
        return Results.Conflict(new { error = "email_taken" });

    var user = new User
    {
        Id = Guid.NewGuid(),
        Email = email,
        PasswordHash = PasswordHasher.Hash(request.Password),
        Plan = PlanTier.Free,
        BetaUltraUntil = string.IsNullOrEmpty(request.BetaInviteCode) ? null : DateTimeOffset.UtcNow.AddMonths(6),
        CreatedAt = DateTimeOffset.UtcNow,
    };
    db.Users.Add(user);
    await db.SaveChangesAsync();

    var access = tokens.IssueAccessToken(user);
    var (refresh, _) = await tokens.IssueRefreshTokenAsync(user);
    return Results.Ok(new AuthResponse(access, refresh, TokenService.AccessTokenMinutes * 60, EffectivePlan(user).ToString().ToLowerInvariant()));
});

auth.MapPost("/login", async (LoginRequest request, NomiDbContext db, TokenService tokens) =>
{
    var email = request.Email.Trim().ToLowerInvariant();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
    if (user is null || user.DisabledAt is not null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        return Results.Unauthorized();

    var access = tokens.IssueAccessToken(user);
    var (refresh, _) = await tokens.IssueRefreshTokenAsync(user);
    return Results.Ok(new AuthResponse(access, refresh, TokenService.AccessTokenMinutes * 60, EffectivePlan(user).ToString().ToLowerInvariant()));
});

auth.MapPost("/refresh", async (RefreshRequest request, NomiDbContext db, TokenService tokens) =>
{
    var hash = TokenService.HashToken(request.RefreshToken);
    var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash);
    if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt < DateTimeOffset.UtcNow || stored.User is null || stored.User.DisabledAt is not null)
        return Results.Unauthorized();

    stored.RevokedAt = DateTimeOffset.UtcNow;
    var access = tokens.IssueAccessToken(stored.User);
    var (refresh, newEntity) = await tokens.IssueRefreshTokenAsync(stored.User, replacedBy: stored.Id);
    stored.ReplacedById = newEntity.Id;
    await db.SaveChangesAsync();
    return Results.Ok(new AuthResponse(access, refresh, TokenService.AccessTokenMinutes * 60, EffectivePlan(stored.User).ToString().ToLowerInvariant()));
});

// ─── Entitlements & usage ────────────────────────────────────────────────

var secured = app.MapGroup("/").RequireAuthorization().RequireRateLimiting("usage");

secured.MapGet("/entitlements", (ClaimsPrincipal principal) =>
{
    var plan = principal.FindFirstValue("plan") ?? "free";
    var tier = Enum.Parse<PlanTier>(plan, ignoreCase: true);
    var now = DateTimeOffset.UtcNow;
    var meters = PlanQuotas.Meters.Select(m => new EntitlementMeter(
        m.Name,
        PlanQuotas.Limit(tier, m),
        m.Period.ToString().ToLowerInvariant(),
        PlanQuotas.PeriodKey(m, now)));
    return Results.Ok(new EntitlementsResponse(plan.ToLowerInvariant(), now.ToUnixTimeSeconds(), meters.ToArray()));
});

secured.MapGet("/usage", async (ClaimsPrincipal principal, NomiDbContext db) =>
{
    var userId = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var user = await db.Users.FindAsync(userId);
    if (user is null) return Results.Unauthorized();

    var now = DateTimeOffset.UtcNow;
    var tier = EffectivePlan(user);
    var result = new List<UsageMeterState>();
    foreach (var meter in PlanQuotas.Meters)
    {
        var periodKey = PlanQuotas.PeriodKey(meter, now);
        var counter = await db.UsageCounters.FirstOrDefaultAsync(c => c.UserId == userId && c.Meter == meter.Name && c.PeriodKey == periodKey);
        result.Add(new UsageMeterState(meter.Name, PlanQuotas.Limit(tier, meter), counter?.Count ?? 0, periodKey));
    }
    return Results.Ok(result);
});

secured.MapPost("/usage", async (UsageIncrement request, ClaimsPrincipal principal, NomiDbContext db) =>
{
    var userId = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var user = await db.Users.FindAsync(userId);
    if (user is null) return Results.Unauthorized();

    var meter = PlanQuotas.Find(request.Meter);
    if (meter is null || request.Amount is < 1 or > 1000)
        return Results.BadRequest(new { error = "invalid_meter" });

    var now = DateTimeOffset.UtcNow;
    var tier = EffectivePlan(user);
    var limit = PlanQuotas.Limit(tier, meter);
    var periodKey = PlanQuotas.PeriodKey(meter, now);

    var counter = await db.UsageCounters.FirstOrDefaultAsync(c => c.UserId == userId && c.Meter == meter.Name && c.PeriodKey == periodKey);
    if (counter is null)
    {
        counter = new UsageCounter { Id = Guid.NewGuid(), UserId = userId, Meter = meter.Name, PeriodKey = periodKey, Count = 0, UpdatedAt = now };
        db.UsageCounters.Add(counter);
    }

    if (limit is not null && counter.Count + request.Amount > limit)
    {
        return Results.Json(new
        {
            error = "quota_exceeded",
            meter = meter.Name,
            limit,
            current = counter.Count,
            plan = tier.ToString().ToLowerInvariant(),
        }, statusCode: StatusCodes.Status409Conflict);
    }

    counter.Count += request.Amount;
    counter.UpdatedAt = now;
    await db.SaveChangesAsync();
    return Results.Ok(new UsageMeterState(meter.Name, limit, counter.Count, periodKey));
});

// Le forfait effectif : Ultra gracieux pendant la bêta si activé.
static PlanTier EffectivePlan(User user) =>
    user.BetaUltraUntil is { } until && until > DateTimeOffset.UtcNow ? PlanTier.Ultra : user.Plan;

app.Run();

// ─── Types ────────────────────────────────────────────────────────────────

public record RegisterRequest(string Email, string Password, string? BetaInviteCode);
public record LoginRequest(string Email, string Password);
public record RefreshRequest(string RefreshToken);
public record AuthResponse(string AccessToken, string RefreshToken, int ExpiresIn, string Plan);
public record EntitlementMeter(string Name, long? Limit, string Period, string PeriodKey);
public record EntitlementsResponse(string Plan, long ServerTime, EntitlementMeter[] Meters);
public record UsageIncrement(string Meter, int Amount);
public record UsageMeterState(string Meter, long? Limit, long Current, string PeriodKey);

public partial class Program { }
