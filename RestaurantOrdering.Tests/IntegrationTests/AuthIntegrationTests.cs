using RestaurantOrdering.Shared.DTOs.Staff;
using System.Net;
using System.Net.Http.Json;
using RestaurantOrdering.Tests.TestInfrastructure;
using Xunit;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class AuthIntegrationTests
    : IntegrationTestBase
{
    public AuthIntegrationTests(
        CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                email = "staff1@restaurant.local",
                password = "Restaurant123!"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await ReadAsync<StaffLoginResponse>(response);
        Assert.Equal("staff1@restaurant.local", login.Email);
        Assert.False(string.IsNullOrWhiteSpace(login.FullName));
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        Assert.True(login.ExpiresAt > DateTime.UtcNow);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", login.Token);
        using var tables = await client.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.OK, tables.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                email = "staff1@restaurant.local",
                password = "WrongPassword123!"
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_WithUnknownEmail_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                email = "unknown@restaurant.local",
                password = "Restaurant123!"
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task StaffEndpoint_WithoutToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync(
            "/api/Tables");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_SecondStaffAccount_CanAccessStaffEndpoint()
    {
        using var client = await CreateClientAsync();
        var token = await LoginAsStaffAsync(client, "staff2@restaurant.local");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StaffEndpoint_WithInvalidToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "invalid.token.value");
        using var response = await client.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterRepeatedInvalidPasswords_IsTemporarilyLocked()
    {
        using var client = await CreateClientAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var invalid = await client.PostAsJsonAsync("/api/Auth/login",
                new { email = "staff1@restaurant.local", password = "WrongPassword123!" });
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        }
        using var valid = await client.PostAsJsonAsync("/api/Auth/login",
            new { email = "staff1@restaurant.local", password = "Restaurant123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, valid.StatusCode);
        using var other = await client.PostAsJsonAsync("/api/Auth/login",
            new { email = "staff2@restaurant.local", password = "Restaurant123!" });
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesOnlyTheCurrentLogin()
    {
        using var first = await CreateClientAsync();
        using var second = CreateAdditionalClient();
        await AuthorizeStaffAsync(first);
        await AuthorizeStaffAsync(second);
        Assert.NotEqual(first.DefaultRequestHeaders.Authorization?.Parameter,
            second.DefaultRequestHeaders.Authorization?.Parameter);

        using var logout = await first.PostAsync("/api/Auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var rejected = await first.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        using var allowed = await second.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task ExpiredSignedToken_IsRejected()
    {
        using var client = await CreateClientAsync();
        var token = await LoginAsStaffAsync(client);
        var original = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
        var tokenId = Assert.Single(original.Claims, claim => claim.Type == "staff_token_id").Value;
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(
            "Integration-tests-only-key-not-for-production-2026"));
        var expired = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: original.Issuer, audience: original.Audiences.Single(),
            claims: new[] { new System.Security.Claims.Claim("staff_token_id", tokenId),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Staff") },
            expires: DateTime.UtcNow.AddMinutes(-1),
            signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(key,
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",
            new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(expired));
        using var response = await client.GetAsync("/api/Tables");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
