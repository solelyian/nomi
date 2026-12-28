using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Nomi.Server.Api;
using Nomi.Server.Auth;
using Nomi.Server.Data;
using Nomi.Server.Email;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();

// Configuration lue à la résolution, pas à l'enregistrement : les tests et les
// commandes peuvent ainsi la remplacer avant le premier usage.
builder.Services.AddDbContext<NomiDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("NomiDb")
        ?? throw new InvalidOperationException("ConnectionStrings:NomiDb manquant.")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<EmailCodes>();
builder.Services.AddSingleton<IEmailSender>(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    if (!string.IsNullOrEmpty(configuration["Email:Smtp:Host"])) return new SmtpEmailSender(configuration);
    if (services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        return ActivatorUtilities.CreateInstance<LogEmailSender>(services);
    throw new InvalidOperationException("Email:Smtp:Host manquant.");
});
builder.Services.AddHostedService<Maintenance>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration, IHostEnvironment, TimeProvider>((options, configuration, environment, clock) =>
    {
        options.MapInboundClaims = false;
        options.TimeProvider = clock;
        options.TokenValidationParameters = TokenService.ValidationParameters(configuration, environment);
        // Un jeton d'accès meurt avec sa session : déconnexion, changement de mot de passe,
        // réutilisation détectée ou suppression du compte prennent effet immédiatement.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal!;
                if (principal.SessionId() is not { } session) { context.Fail("session"); return; }
                var userId = principal.UserId();
                var now = clock.GetUtcNow();
                var db = context.HttpContext.RequestServices.GetRequiredService<NomiDbContext>();
                var active = await db.RefreshTokens.AnyAsync(t => t.UserId == userId && t.FamilyId == session && t.RevokedAt == null && t.ExpiresAt > now);
                if (!active) context.Fail("session_revoked");
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var code = context.AuthenticateFailure?.Message == "session_revoked" ? "session_revoked" : "unauthorized";
                await Problems.Unauthorized(code).ExecuteAsync(context.HttpContext);
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");

// Rate limiting — anti force brute sur l'auth (par IP), anti abus sur le reste (par compte).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            context.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
        await Problems.Error(StatusCodes.Status429TooManyRequests, "rate_limited", "Trop de requêtes, réessayez plus tard.")
            .ExecuteAsync(context.HttpContext);
    };
    options.AddPolicy("auth", context => Window(context, "auth", 20, context.Connection.RemoteIpAddress?.ToString()));
    options.AddPolicy("user", context => Window(context, "user", 240,
        context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString()));
});

builder.Services.AddHealthChecks().AddDbContextCheck<NomiDbContext>(tags: ["ready"]);

var app = builder.Build();

if (await Commands.RunAsync(app, args) is { } exitCode) return exitCode;

if (app.Configuration.GetValue("Database:MigrateOnStartup", app.Environment.IsDevelopment()))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<NomiDbContext>().Database.MigrateAsync();
}

// En-têtes de sécurité — API JSON, pas de contenu.
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.CacheControl = "no-store";
    await next();
});

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Vivacité : le processus répond. Disponibilité : la base répond aussi.
app.MapHealthChecks("/healthz", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/readyz", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapOpenApi("/openapi/{documentName}.json");

var v1 = app.MapGroup("/v1");
v1.MapAuth();
v1.MapAccount();
v1.MapUsage();

await app.RunAsync();
return 0;

static RateLimitPartition<string> Window(HttpContext context, string policy, int fallback, string? partition)
{
    var limit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue($"RateLimits:{policy}PerMinute", fallback);
    return RateLimitPartition.GetFixedWindowLimiter($"{policy}:{partition ?? "unknown"}", _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = limit,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
    });
}

public partial class Program { }
