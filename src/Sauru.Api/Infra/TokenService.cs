using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Sauru.Api.Contracts;

namespace Sauru.Api.Infra;

public sealed record TokenResult(string Token, DateTime ExpiresAt);

public class TokenService(IConfiguration configuration)
{
    public const string StampClaim = "stamp";
    public const string LoginClaim = "login";
    public const string RoleClaim = "role";

    private readonly IConfiguration _configuration = configuration;

    public TokenResult Generate(ManagerProfileDto manager, string stamp)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentException.ThrowIfNullOrWhiteSpace(stamp);

        var expirationMinutes = _configuration.GetValue("Jwt:ExpirationMinutes", 480);
        if (expirationMinutes <= 0)
            expirationMinutes = 480;

        var expiresAt = DateTime.UtcNow.AddMinutes(expirationMinutes);
        var key = CreateSigningKey(_configuration);
        var issuer = GetIssuer(_configuration);
        var audience = GetAudience(_configuration);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = manager.Id.ToString(),
                [JwtRegisteredClaimNames.Email] = manager.Email,
                [JwtRegisteredClaimNames.Name] = manager.Name,
                [JwtRegisteredClaimNames.UniqueName] = manager.Login,
                [LoginClaim] = manager.Login,
                [RoleClaim] = manager.Role,
                [StampClaim] = stamp
            }
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new TokenResult(token, expiresAt);
    }

    public TokenValidationParameters CreateValidationParameters() =>
        BuildValidationParameters(_configuration);

    public static TokenValidationParameters BuildValidationParameters(IConfiguration configuration) =>
        new()
        {
            ValidateIssuer = true,
            ValidIssuer = GetIssuer(configuration),
            ValidateAudience = true,
            ValidAudience = GetAudience(configuration),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = CreateSigningKey(configuration),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

    public static string ResolveSigningKeyValue(IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key))
            key = configuration["JWT_KEY"];

        return key ?? string.Empty;
    }

    private static SymmetricSecurityKey CreateSigningKey(IConfiguration configuration)
    {
        var key = ResolveSigningKeyValue(configuration);
        if (Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Configure Jwt:Key com pelo menos 32 bytes (variável JWT_KEY no Docker).");

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }

    private static string GetIssuer(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["Jwt:Issuer"]) ? "Sauru.Api" : configuration["Jwt:Issuer"]!;

    private static string GetAudience(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["Jwt:Audience"]) ? "Sauru.Web" : configuration["Jwt:Audience"]!;
}
