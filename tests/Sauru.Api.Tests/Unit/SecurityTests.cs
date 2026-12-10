using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Tests.Unit;

public class SecurityTests
{
    private static IConfiguration BuildJwtConfig(string? key = null, int expirationMinutes = 60) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = key ?? "sauru-unit-test-jwt-signing-key-with-at-least-32-bytes!",
                ["Jwt:Issuer"] = "Sauru.Api",
                ["Jwt:Audience"] = "Sauru.Web",
                ["Jwt:ExpirationMinutes"] = expirationMinutes.ToString()
            })
            .Build();

    [Fact]
    public void PasswordHasher_GeneratesSaltedHash_AndVerifiesCorrectPassword()
    {
        const string password = "Sauru@2026!Secure";

        var hash1 = PasswordHasher.Hash(password);
        var hash2 = PasswordHasher.Hash(password);

        Assert.False(string.IsNullOrWhiteSpace(hash1));
        Assert.DoesNotContain(password, hash1, StringComparison.Ordinal);
        Assert.NotEqual(hash1, hash2);
        Assert.True(PasswordHasher.Verify(password, hash1));
        Assert.True(PasswordHasher.Verify(password, hash2));
    }

    [Theory]
    [InlineData("SenhaErrada@2026")]
    [InlineData("")]
    [InlineData("sauru@2026")]
    public void PasswordHasher_Verify_ReturnsFalse_ForWrongPassword(string wrongPassword)
    {
        var hash = PasswordHasher.Hash("Sauru@2026");

        Assert.False(PasswordHasher.Verify(wrongPassword, hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid-hash-format")]
    [InlineData("1000.notbase64.notbase64")]
    public void PasswordHasher_Verify_ReturnsFalse_ForMalformedStoredHash(string malformedHash)
    {
        Assert.False(PasswordHasher.Verify("Sauru@2026", malformedHash));
    }

    [Fact]
    public async Task TokenService_Generate_ProducesValidJwt_WithExpectedClaimsAndStamp()
    {
        var service = new TokenService(BuildJwtConfig());
        var profile = new ManagerProfileDto(
            Id: 42,
            Login: "gestor.regional",
            Name: "Gestor Regional de Saúde",
            Email: "gestor@saude.sc.gov.br",
            Role: "RegionalManager");
        const string stamp = "stamp-abc-123456";

        var result = service.Generate(profile, stamp);

        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.True(result.ExpiresAt > DateTime.UtcNow.AddMinutes(30));

        var handler = new JsonWebTokenHandler();
        var validation = await handler.ValidateTokenAsync(result.Token, service.CreateValidationParameters());

        Assert.True(validation.IsValid);
        Assert.Equal("42", validation.Claims[JwtRegisteredClaimNames.Sub]?.ToString());
        Assert.Equal("gestor@saude.sc.gov.br", validation.Claims[JwtRegisteredClaimNames.Email]?.ToString());
        Assert.Equal(stamp, validation.Claims["stamp"]?.ToString());

        var roleClaim = validation.ClaimsIdentity.FindFirst(ClaimTypes.Role)?.Value
            ?? validation.ClaimsIdentity.FindFirst("role")?.Value;
        Assert.Equal("RegionalManager", roleClaim);

        var loginClaim = validation.ClaimsIdentity.FindFirst("login")?.Value
            ?? validation.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value;
        Assert.Equal("gestor.regional", loginClaim);
    }

    [Fact]
    public async Task TokenService_Validation_RejectsTokenSignedWithDifferentKey()
    {
        var issuerService = new TokenService(BuildJwtConfig("key-one-super-secret-value-at-least-32-bytes-long!"));
        var verifierService = new TokenService(BuildJwtConfig("key-two-different-secret-at-least-32-bytes-long!"));
        var profile = new ManagerProfileDto(1, "gestor.regional", "Gestor", "gestor@saude.sc.gov.br", "RegionalManager");

        var tokenResult = issuerService.Generate(profile, "stamp-xyz");
        var handler = new JsonWebTokenHandler();
        var validation = await handler.ValidateTokenAsync(tokenResult.Token, verifierService.CreateValidationParameters());

        Assert.False(validation.IsValid);
    }

    [Fact]
    public void SessionCache_ReturnsHitAfterSet_AndMissAfterInvalidate()
    {
        var cache = new SessionCache(TimeSpan.FromSeconds(30));
        var entry = new SessionEntry(UserId: 7, Stamp: "stamp-01", Active: true);

        cache.Set(7, entry);
        var found = cache.TryGet(7, out var cached);

        Assert.True(found);
        Assert.Equal(entry, cached);

        cache.Invalidate(7);
        var foundAfterInvalidate = cache.TryGet(7, out var afterInvalidate);

        Assert.False(foundAfterInvalidate);
        Assert.Null(afterInvalidate);
    }

    [Fact]
    public async Task SessionCache_ExpiresEntry_AfterTtlElapsed()
    {
        var cache = new SessionCache(TimeSpan.FromMilliseconds(40));
        cache.Set(9, new SessionEntry(9, "stamp-ttl", true));

        Assert.True(cache.TryGet(9, out _));

        await Task.Delay(80);

        Assert.False(cache.TryGet(9, out var expired));
        Assert.Null(expired);
    }
}
