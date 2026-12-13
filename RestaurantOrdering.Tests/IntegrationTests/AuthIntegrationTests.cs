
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
}
