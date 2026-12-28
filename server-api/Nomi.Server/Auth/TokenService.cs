using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Nomi.Server.Data;

namespace Nomi.Server.Auth;

/// JWT d'accès court (15 min) + jeton de rafraîchissement opaque rotatif (30 j).
/// La clé symétrique vient de la configuration — secret d'infrastructure, jamais en base.
public class TokenService(IConfiguration configuration, IHostEnvironment environment, NomiDbContext db, TimeProvider clock)
{
    public const int AccessTokenMinutes = 15;
    public const int RefreshTokenDays = 30;
    public const string Issuer = "nomi-server";
    public const string Audience = "nomi-app";
    public const string SessionClaim = "sid";

    /// `expectedPasswordHash` : la connexion n'aboutit que si le mot de passe vérifié est
    /// toujours celui du compte au moment d'émettre (pas de session après une réinitialisation).
    public Task<TokenPair?> IssueAsync(User user, string? device, string? expectedPasswordHash = null) =>
        Serialized(user.Id, async () =>
        {
            if (expectedPasswordHash is not null &&
                !await db.Users.AnyAsync(u => u.Id == user.Id && u.PasswordHash == expectedPasswordHash && u.DisabledAt == null))
                return null;
            return await IssueCoreAsync(user, device, null, null);
        });

    /// Rotation stricte : le jeton présenté est révoqué et remplacé dans la même transaction.
    /// Un jeton déjà tourné qui revient signale un vol — toute la session est alors révoquée.
    public async Task<RefreshOutcome> RotateAsync(string presented, string? device)
    {
        var hash = Hash(presented);
        var owner = await db.RefreshTokens.AsNoTracking().Where(t => t.TokenHash == hash).Select(t => (Guid?)t.UserId).FirstOrDefaultAsync();
        if (owner is not { } userId) return new RefreshOutcome(null, null, false);
        return await Serialized(userId, async () =>
        {
            var now = clock.GetUtcNow();
            var claimed = await db.RefreshTokens
                .Where(t => t.TokenHash == hash && t.RevokedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
            var stored = await db.RefreshTokens.Include(t => t.User).FirstAsync(t => t.TokenHash == hash);
            if (claimed == 0)
            {
                var reused = stored.ReplacedById is not null;
                if (reused) await RevokeCoreAsync(userId, stored.FamilyId, null);
                return new RefreshOutcome(null, null, reused);
            }
            if (stored.User is not { DisabledAt: null } user) return new RefreshOutcome(null, null, false);
            return new RefreshOutcome(await IssueCoreAsync(user, device ?? stored.Device, stored.FamilyId, stored), user, false);
        });
    }

    public Task<int> RevokeFamilyAsync(Guid userId, Guid familyId) =>
        Serialized(userId, () => RevokeCoreAsync(userId, familyId, null));

    public Task<int> RevokeAllAsync(Guid userId, Guid? except = null) =>
        Serialized(userId, () => RevokeCoreAsync(userId, null, except));

    private Task<int> RevokeCoreAsync(Guid userId, Guid? familyId, Guid? except)
    {
        var now = clock.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && (familyId == null || t.FamilyId == familyId) && t.FamilyId != except)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    /// Verrou transactionnel par compte : émission, rotation et révocation d'un même compte
    /// passent l'une après l'autre, donc une révocation ne peut pas manquer un jeton en cours d'émission.
    private async Task<T> Serialized<T>(Guid userId, Func<Task<T>> work)
    {
        var owned = db.Database.CurrentTransaction is null;
        await using var transaction = owned ? await db.Database.BeginTransactionAsync() : null;
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 0))");
        var result = await work();
        if (transaction is not null) await transaction.CommitAsync();
        return result;
    }

    private async Task<TokenPair> IssueCoreAsync(User user, string? device, Guid? familyId, RefreshToken? replaces)
    {
        var now = clock.GetUtcNow();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            FamilyId = familyId ?? Guid.NewGuid(),
            TokenHash = Hash(token),
            Device = device,
            CreatedAt = now,
            ExpiresAt = now.AddDays(RefreshTokenDays),
        };
        db.RefreshTokens.Add(entity);
        if (replaces is not null) replaces.ReplacedById = entity.Id;
        await db.SaveChangesAsync();

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(SessionClaim, entity.FamilyId.ToString()),
        };
        var jwt = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.UtcDateTime.AddMinutes(AccessTokenMinutes),
            signingCredentials: new SigningCredentials(Key(configuration, environment), SecurityAlgorithms.HmacSha256));
        return new TokenPair(new JwtSecurityTokenHandler().WriteToken(jwt), token, AccessTokenMinutes * 60, entity.FamilyId);
    }


    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static SymmetricSecurityKey Key(IConfiguration configuration, IHostEnvironment environment)
    {
        var key = configuration["Auth:SigningKey"];
        if (string.IsNullOrEmpty(key) || key.Length < 32)
        {
            if (environment.IsDevelopment()) key = "dev-only-signing-key-not-for-production-use";
            else throw new InvalidOperationException("Auth:SigningKey manquant ou trop court (32 caractères minimum).");
        }
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }

    public static TokenValidationParameters ValidationParameters(IConfiguration configuration, IHostEnvironment environment) => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = Key(configuration, environment),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.Sub,
    };
}

public record TokenPair(string AccessToken, string RefreshToken, int ExpiresIn, Guid SessionId);
public record RefreshOutcome(TokenPair? Tokens, User? User, bool Reused);
