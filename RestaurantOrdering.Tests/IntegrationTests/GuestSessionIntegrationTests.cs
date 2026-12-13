
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class GuestSessionIntegrationTests : IntegrationTestBase
{
    public GuestSessionIntegrationTests(
        CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task Join_WithValidAccessCode_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = table.AccessCode });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.False(string.IsNullOrWhiteSpace(
            json.RootElement.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Join_WithInvalidAccessCode_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = "INVALID123" });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Join_WithShortAccessCode_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = "123" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Join_WithEmptyAccessCode_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = "" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Join_WhenTableIsClosed_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = table.AccessCode });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Join_AfterTableIsClosed_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        using var closeResponse = await client.PostAsync(
            $"/api/Tables/{table.TableId}/close",
            null);

        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);

        using var joinResponse = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = table.AccessCode });

        Assert.Equal(
            HttpStatusCode.NotFound,
            joinResponse.StatusCode);
    }
}
