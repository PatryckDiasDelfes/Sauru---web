using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Sauru.Api.Infra;

public class CurrentUser(IHttpContextAccessor httpContextAccessor)
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    private ClaimsPrincipal Principal =>
        _httpContextAccessor.HttpContext?.User
        ?? throw new UnauthorizedException("Usuário não autenticado.");

    public long Id => Principal.GetUserId();

    public string Login =>
        Principal.FindFirstValue(TokenService.LoginClaim)
        ?? Principal.FindFirstValue(JwtRegisteredClaimNames.UniqueName)
        ?? Principal.FindFirstValue(ClaimTypes.Name)
        ?? string.Empty;

    public string Name =>
        Principal.FindFirstValue(JwtRegisteredClaimNames.Name)
        ?? Principal.FindFirstValue(ClaimTypes.Name)
        ?? string.Empty;

    public string Email =>
        Principal.FindFirstValue(ClaimTypes.Email)
        ?? Principal.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? string.Empty;

    public string Role =>
        Principal.FindFirstValue(ClaimTypes.Role)
        ?? Principal.FindFirstValue(TokenService.RoleClaim)
        ?? string.Empty;

    public string Stamp => Principal.GetStampOrNull() ?? string.Empty;
}

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserIdOrNull(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

    public static long GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.GetUserIdOrNull();
        if (!long.TryParse(raw, out var id))
            throw new UnauthorizedException("Identificador do usuário ausente no token.");

        return id;
    }

    public static string? GetStampOrNull(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(TokenService.StampClaim);
}
