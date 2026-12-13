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

}
