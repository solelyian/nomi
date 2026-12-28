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

    public async Task<TokenPair> IssueAsync(User user, string? device, Guid? familyId = null, RefreshToken? replaces = null)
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

    /// Rotation stricte : le jeton présenté est révoqué de façon atomique. Un jeton déjà
    /// tourné qui revient signale un vol — toute la session est alors révoquée.
    public async Task<RefreshOutcome> RotateAsync(string presented, string? device)
    {
        var now = clock.GetUtcNow();
        var hash = Hash(presented);
        var claimed = await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
        var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (claimed == 0)
        {
            if (stored?.ReplacedById is not null) await RevokeFamilyAsync(stored.UserId, stored.FamilyId);
            return new RefreshOutcome(null, null, stored?.ReplacedById is not null);
        }
        if (stored?.User is not { DisabledAt: null } user) return new RefreshOutcome(null, null, false);
        return new RefreshOutcome(await IssueAsync(user, device ?? stored.Device, stored.FamilyId, stored), user, false);
    }

    public Task<int> RevokeFamilyAsync(Guid userId, Guid familyId)
    {
        var now = clock.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    public Task<int> RevokeAllAsync(Guid userId, Guid? except = null)
    {
        var now = clock.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.FamilyId != except)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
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
