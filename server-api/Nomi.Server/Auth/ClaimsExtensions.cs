using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Nomi.Server.Auth;

public static class ClaimsExtensions
{
    public static Guid UserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static Guid? SessionId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(TokenService.SessionClaim), out var id) ? id : null;
}
