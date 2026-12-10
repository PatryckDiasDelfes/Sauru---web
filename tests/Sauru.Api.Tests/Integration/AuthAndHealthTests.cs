using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sauru.Api.Contracts;

namespace Sauru.Api.Tests.Integration;

[Collection("sauru-api")]
public class AuthAndHealthTests(ApiFixture fixture)
{
    [Fact]
    public async Task Health_ReturnsOk_WithDatabaseConnectedAndLoadedData()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthStatusDto>();
        Assert.NotNull(body);
        Assert.Equal("ok", body!.Status);
        Assert.Equal("ok", body.Database);
        Assert.True(body.DataLoaded);
        Assert.True(body.LoadedRecords > 0);
    }

    [Fact]
    public async Task HealthLive_ReturnsOk_WithoutAuthentication()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RegionsEndpoint_Returns401Unauthorized_WhenRequestIsAnonymous()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/regions");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_Returns401Unauthorized()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(ApiFixture.ManagerLogin, "SenhaIncorreta@999"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(ApiFixture.ManagerLogin)]
    [InlineData(ApiFixture.ManagerEmail)]
    public async Task Login_WithValidLoginOrEmail_ReturnsJwt_AndMeReturnsProfile(string loginIdentifier)
    {
        var client = fixture.CreateAnonymousClient();

        var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(loginIdentifier, ApiFixture.ManagerPassword));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginPayload = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginPayload);
        Assert.False(string.IsNullOrWhiteSpace(loginPayload!.Token));
        Assert.Equal(ApiFixture.ManagerEmail, loginPayload.Email);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginPayload.Token);
        var meResponse = await client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var profile = await meResponse.Content.ReadFromJsonAsync<ManagerProfileDto>();
        Assert.NotNull(profile);
        Assert.Equal(ApiFixture.ManagerLogin, profile!.Login);
        Assert.Equal(ApiFixture.ManagerEmail, profile.Email);
    }

    [Fact]
    public async Task Logout_ImmediatelyInvalidatesPreviousJwt()
    {
        var client = await fixture.LoginFreshClientAsync();

        var beforeLogout = await client.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.OK, beforeLogout.StatusCode);

        var logoutResponse = await client.PostAsync("/auth/logout", content: null);
        Assert.True(
            logoutResponse.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent,
            $"Expected 200 or 204 from /auth/logout, got {logoutResponse.StatusCode}");

        // The previous token must be rejected immediately after logout (session stamp rotated + cache invalidated)
        var afterLogout = await client.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);

        // Clear fixture cache because logout rotated the shared manager's session stamp
        fixture.ClearCachedTokens();
    }
}
