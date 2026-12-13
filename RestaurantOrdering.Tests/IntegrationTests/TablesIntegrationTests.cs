
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class TablesIntegrationTests : IntegrationTestBase
{
    public TablesIntegrationTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task GetTables_WithoutToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/Tables");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetTables_AsStaff_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.GetAsync("/api/Tables");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateTable_WithValidName_ReturnsCreated()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name = "Integrációs tesztasztal" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateTable_WithEmptyName_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name = "" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateTable_WithDuplicateName_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        const string name = "Duplikált tesztasztal";

        using var first = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var second = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name });

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WithValidTable_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WhenAlreadyOpen_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var first = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WithUnknownTable_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = 99999 });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task CloseTable_WithoutOpenSession_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var response = await client.PostAsync(
            $"/api/Tables/{table.TableId}/close",
            null);

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task CloseTable_WithEmptySession_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        using var response = await client.PostAsync(
            $"/api/Tables/{table.TableId}/close",
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }


    [Fact]
    public async Task CloseTable_WithUnservedOrder_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(client, table.TableId);
        await AuthorizeGuestAsync(client, table.AccessCode);

        var menuItemId =
            await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);

        using var orderResponse = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                new
                {
                    menuItemId,
                    quantity = 1,
                    note = ""
                }
                }
            });

        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);

        await AuthorizeStaffAsync(client);

        using var closeResponse = await client.PostAsync(
            $"/api/Tables/{table.TableId}/close",
            null);

        Assert.Equal(
            HttpStatusCode.Conflict,
            closeResponse.StatusCode);
    }

}
