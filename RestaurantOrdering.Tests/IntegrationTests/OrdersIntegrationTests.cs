
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class OrdersIntegrationTests : IntegrationTestBase
{
    public OrdersIntegrationTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private async Task<int> PrepareGuestAndGetMenuItemAsync(
        HttpClient client)
    {
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        await AuthorizeGuestAsync(client, table.AccessCode);

        return await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);
    }

    [Fact]
    public async Task CreateOrder_WithValidData_ReturnsCreated()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId,
                        quantity = 2,
                        note = "Kevés sóval"
                    }
                }
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithoutGuestToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId = 1,
                        quantity = 1,
                        note = ""
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithEmptyItems_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new { items = Array.Empty<object>() });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithQuantityZero_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId,
                        quantity = 0,
                        note = ""
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithQuantityAboveTwenty_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId,
                        quantity = 21,
                        note = ""
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithUnknownMenuItem_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId = 99999,
                        quantity = 1,
                        note = ""
                    }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithDuplicateMenuItems_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new { menuItemId, quantity = 1, note = "" },
                    new { menuItemId, quantity = 2, note = "" }
                }
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task GetOrders_AsGuest_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new { menuItemId, quantity = 1, note = "" }
                }
            });

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        using var response = await client.GetAsync("/api/guest/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetSessionSummary_AsGuest_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new { menuItemId, quantity = 2, note = "" }
                }
            });

        using var response = await client.GetAsync(
            "/api/guest/orders/session-summary");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetOrders_WithoutGuestToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/guest/orders");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetSessionSummary_WithoutGuestToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync(
            "/api/guest/orders/session-summary");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WithUnavailableItem_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Ideiglenesen nem rendelhető",
                description = "Teszt",
                price = 1000,
                menuCategoryId = 1
            });

        createResponse.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await createResponse.Content.ReadAsStringAsync());

        var itemId = json.RootElement.GetProperty("id").GetInt32();

        await client.PatchAsJsonAsync(
            $"/api/staff/menu/{itemId}/availability",
            new { isAvailable = false });

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(client, table.TableId);
        await AuthorizeGuestAsync(client, table.AccessCode);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                new
                {
                    menuItemId = itemId,
                    quantity = 1,
                    note = ""
                }
                }
            });

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task OldGuestToken_AfterSessionClosed_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(client, table.TableId);

        using var joinResponse = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = table.AccessCode });

        joinResponse.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await joinResponse.Content.ReadAsStringAsync());

        var guestToken = json.RootElement
            .GetProperty("token").GetString();

        using var closeResponse = await client.PostAsync(
            $"/api/Tables/{table.TableId}/close",
            null);

        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer", guestToken);

        using var ordersResponse = await client.GetAsync("/api/guest/orders");

        Assert.Equal(
            HttpStatusCode.Conflict,
            ordersResponse.StatusCode);
    }
}
