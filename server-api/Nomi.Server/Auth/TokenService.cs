using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Nomi.Server.Data;

namespace Nomi.Server.Auth;

/// JWT d'accès court (15 min) + jeton de rafraîchissement opaque rotatif (30 j).
/// La clé symétrique vient de la configuration — secret d'infrastructure, jamais en base.
public class TokenService(IConfiguration configuration, NomiDbContext db)
{
    public const int AccessTokenMinutes = 15;
    public const int RefreshTokenDays = 30;

    public string IssueAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey()));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("plan", user.Plan.ToString()),
        };
        var token = new JwtSecurityToken(
            issuer: "nomi-server",
            audience: "nomi-app",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<(string token, RefreshToken entity)> IssueRefreshTokenAsync(User user, Guid? replacedBy = null)
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(bytes);
        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(token),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(RefreshTokenDays),
            ReplacedById = replacedBy,
        };
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync();
        return (token, entity);
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    private string SigningKey()
    {
        var key = configuration["Auth:SigningKey"];
        if (string.IsNullOrEmpty(key) || key.Length < 32)
        {
            if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development"
                || Environment.GetEnvironmentVariable("NOMI_TEST_MODE") == "1")
            {
                return "dev-only-signing-key-not-for-production-use";
            }
            throw new InvalidOperationException("Auth:SigningKey manquant ou trop court (32 caractères minimum).");
        }
        return key;
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = "nomi-server",
        ValidAudience = "nomi-app",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey())),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
    };
}
