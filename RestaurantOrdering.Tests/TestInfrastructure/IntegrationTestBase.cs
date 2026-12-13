
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace RestaurantOrdering.Tests.TestInfrastructure;

[Collection("Integration tests")]
public abstract class IntegrationTestBase
{
    protected readonly CustomWebApplicationFactory Factory;

    protected IntegrationTestBase(
        CustomWebApplicationFactory factory)
    {
        Factory = factory;
    }

    protected async Task<HttpClient> CreateClientAsync()
    {
        var client = Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        await Factory.ResetDatabaseAsync();

        return client;
    }

    protected async Task<string> LoginAsStaffAsync(
        HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                email = "staff1@restaurant.local",
                password = "Restaurant123!"
            });

        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var token = json.RootElement
            .GetProperty("token")
            .GetString();

        return token!;
    }

    protected async Task AuthorizeStaffAsync(
        HttpClient client)
    {
        var token = await LoginAsStaffAsync(client);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token);
    }

    protected async Task AuthorizeGuestAsync(
        HttpClient client,
        string accessCode)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new
            {
                accessCode
            });

        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var token = json.RootElement
            .GetProperty("token")
            .GetString();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token);
    }
}
