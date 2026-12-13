using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Net;
using System.Net.Http.Json;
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
        var order = await ReadAsync<OrderResponseDto>(response);
        var menuItem = Assert.Single(await GetMenuItemsAsync(client), item => item.Id == menuItemId);
        var item = Assert.Single(order.Items);
        Assert.Equal(menuItemId, item.MenuItemId);
        Assert.Equal(menuItem.Name, item.ItemName);
        Assert.Equal(menuItem.Price, item.UnitPrice);
        Assert.Equal(2, item.Quantity);
        Assert.Equal("Kevés sóval", item.Note);
        Assert.Equal(menuItem.Price * 2, item.Subtotal);
        Assert.Equal(item.Subtotal, order.TotalAmount);
        Assert.Equal("Submitted", order.Status);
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

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task CreateOrder_WithNonPositiveQuantity_ReturnsBadRequest(int quantity)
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
                        quantity,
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
        var created = await ReadAsync<OrderResponseDto>(createResponse);
        var order = Assert.Single(await ReadAsync<List<OrderResponseDto>>(response));
        Assert.Equal(created.Id, order.Id);
        Assert.Equal(created.TotalAmount, order.TotalAmount);
        Assert.Equal(menuItemId, Assert.Single(order.Items).MenuItemId);
    }

    [Fact]
    public async Task GetSessionSummary_AsGuest_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var menuItemId =
            await PrepareGuestAndGetMenuItemAsync(client);

        using var created = await client.PostAsJsonAsync(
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

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var menuItem = Assert.Single(await GetMenuItemsAsync(client), item => item.Id == menuItemId);
        var summary = await ReadAsync<GuestSessionSummaryDto>(response);
        Assert.Equal(1, summary.OrderCount);
        Assert.Equal(menuItem.Price * 2, summary.TotalAmount);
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

        var itemId = (await ReadAsync<MenuItemDto>(createResponse)).Id;

        using var unavailable = await client.PatchAsJsonAsync(
            $"/api/staff/menu/{itemId}/availability",
            new { isAvailable = false, version = 0 });
        unavailable.EnsureSuccessStatusCode();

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

        var guestToken = (await ReadAsync<GuestSessionJoinResponse>(joinResponse)).Token;

        using var closeResponse = await client.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(client, table.TableId)}", null);

        Assert.Equal(HttpStatusCode.NoContent, closeResponse.StatusCode);

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer", guestToken);

        using var ordersResponse = await client.GetAsync("/api/guest/orders");

        Assert.Equal(
            HttpStatusCode.Conflict,
            ordersResponse.StatusCode);
    }

    [Fact]
    public async Task Order_NullItem_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        var table = await OpenFirstTableAsync(client);
        await AuthorizeGuestAsync(client, table.AccessCode);
        using var response = await client.PostAsJsonAsync("/api/guest/orders", new { items = new object?[] { null } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_IgnoresClientSuppliedPrices()
    {
        // Arrange
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        var menu = await GetMenuItemsAsync(staff);
        var item = menu[0];
        var secondItem = menu[1];
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);

        // Act
        using var response = await guest.PostAsJsonAsync("/api/guest/orders", new
        {
            totalAmount = 1,
            items = new[]
            {
                new { menuItemId = item.Id, quantity = 2, unitPrice = 1, subtotal = 2 },
                new { menuItemId = secondItem.Id, quantity = 3, unitPrice = 1, subtotal = 3 }
            }
        });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await ReadAsync<OrderResponseDto>(response);
        var expected = item.Price * 2 + secondItem.Price * 3;
        Assert.Equal(expected, order.TotalAmount);
        Assert.Equal(item.Price, Assert.Single(order.Items, row => row.MenuItemId == item.Id).UnitPrice);
        Assert.Equal(secondItem.Price, Assert.Single(order.Items, row => row.MenuItemId == secondItem.Id).UnitPrice);
        var stored = Assert.Single(await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders"));
        Assert.Equal(expected, stored.TotalAmount);
    }

    [Fact]
    public async Task ExistingOrder_RetainsOriginalDetailsAfterMenuUpdateAndDeletion()
    {
        // Arrange
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        var categories = await GetAsync<List<MenuCategoryDto>>(staff, "/api/Menu");
        var category = categories.First(category => category.Items.Count > 0);
        var item = category.Items[0];
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var created = await SubmitOrderAsync(guest, item.Id, 2, "Kevés sóval");

        // Act
        using var updated = await staff.PutAsJsonAsync($"/api/staff/menu/{item.Id}", new
        {
            name = "Updated test item", description = "Updated", price = (int)item.Price + 100,
            menuCategoryId = category.Id, isAvailable = true, version = item.Version
        });
        updated.EnsureSuccessStatusCode();
        // Assert
        var changed = Assert.Single(await GetMenuItemsAsync(staff), row => row.Id == item.Id);
        Assert.NotEqual(item.Price, changed.Price);
        Assert.NotEqual(item.Name, changed.Name);
        await AssertOriginalOrderAsync(guest, created.Id, item);

        using var deleted = await staff.DeleteAsync($"/api/staff/menu/{item.Id}?version={changed.Version}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.DoesNotContain(await GetMenuItemsAsync(staff), row => row.Id == item.Id);
        await AssertOriginalOrderAsync(guest, created.Id, item);
    }

    private static async Task AssertOriginalOrderAsync(HttpClient guest, int id, MenuItemDto original)
    {
        var order = Assert.Single(await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders"));
        Assert.Equal(id, order.Id);
        var item = Assert.Single(order.Items);
        Assert.Equal(original.Id, item.MenuItemId);
        Assert.Equal(original.Name, item.ItemName);
        Assert.Equal(original.Price, item.UnitPrice);
        Assert.Equal(2, item.Quantity);
        Assert.Equal("Kevés sóval", item.Note);
        Assert.Equal(original.Price * 2, item.Subtotal);
        Assert.Equal(item.Subtotal, order.TotalAmount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task CreateOrder_WithBoundaryQuantity_ReturnsCreated(int quantity)
    {
        using var client = await CreateClientAsync();
        var itemId = await PrepareGuestAndGetMenuItemAsync(client);
        var order = await SubmitOrderAsync(client, itemId, quantity);
        Assert.Equal(quantity, Assert.Single(order.Items).Quantity);
    }

    [Fact]
    public async Task CreateOrder_WithTooLongNote_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        var menuItemId = await PrepareGuestAndGetMenuItemAsync(client);
        using var response = await client.PostAsJsonAsync("/api/guest/orders", new
        {
            items = new[] { new { menuItemId, quantity = 1, note = new string('a', 501) } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetAsync<List<OrderResponseDto>>(client, "/api/guest/orders"));
    }

    [Fact]
    public async Task SessionSummary_ExcludesRejectedOrdersAndShowsRejectionReason()
    {
        // Arrange
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        var first = await SubmitOrderAsync(guest, item.Id, 2);
        var rejected = await SubmitOrderAsync(guest, item.Id, 3);
        var before = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
        Assert.Equal(2, before.OrderCount);
        Assert.Equal(item.Price * 5, before.TotalAmount);

        // Act
        await SetStatusAsync(staff, rejected.Id, "Rejected", "Elfogyott");

        // Assert
        var orders = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
        Assert.Equal(new[] { first.Id, rejected.Id }, orders.Select(order => order.Id).OrderBy(id => id).ToArray());
        var stored = Assert.Single(orders, order => order.Id == rejected.Id);
        Assert.Equal("Rejected", stored.Status);
        Assert.Equal("Elfogyott", stored.RejectionReason);
        var summary = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
        Assert.Equal(1, summary.OrderCount);
        Assert.Equal(item.Price * 2, summary.TotalAmount);
        Assert.Equal(first.TotalAmount, summary.TotalAmount);
        var current = Assert.Single(await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables"), row => row.Id == table.TableId);
        Assert.Equal(summary.TotalAmount, current.CurrentSessionTotal);
    }

    [Fact]
    public async Task RetryOrder_WithSameRequestId_CreatesOnlyOneOrder()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        var requestId = Guid.NewGuid();
        var body = new { requestId, items = new[] { new { menuItemId = item.Id, quantity = 2, note = "Test" } } };
        using var first = await guest.PostAsJsonAsync("/api/guest/orders", body);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var created = await ReadAsync<OrderResponseDto>(first);
        // Retry must still work when the item is no longer available.
        using var unavailable = await staff.PatchAsJsonAsync($"/api/staff/menu/{item.Id}/availability",
            new { isAvailable = false, version = item.Version });
        unavailable.EnsureSuccessStatusCode();
        using var retry = await guest.PostAsJsonAsync("/api/guest/orders", body);
        var repeated = await ReadAsync<OrderResponseDto>(retry);
        Assert.Equal(created.Id, repeated.Id);
        Assert.Equal(created.TotalAmount, repeated.TotalAmount);
        using var different = await guest.PostAsJsonAsync("/api/guest/orders",
            new { requestId, items = new[] { new { menuItemId = item.Id, quantity = 3, note = "Test" } } });
        Assert.Equal(HttpStatusCode.Conflict, different.StatusCode);
        Assert.Equal(created.Id, Assert.Single(await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders")).Id);
    }

    [Fact]
    public async Task RetryOrder_AfterRejoiningSameSession_UsesOriginalRequestId()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        var request = new CreateOrderRequest
        {
            RequestId = Guid.NewGuid(),
            Items = new() { new CreateOrderItemRequest { MenuItemId = item.Id, Quantity = 2, Note = "Test" } }
        };
        var savedRequest = System.Text.Json.JsonSerializer.Serialize(request);
        using var first = await guest.PostAsJsonAsync("/api/guest/orders", request);
        var original = await ReadAsync<OrderResponseDto>(first);

        using var rejoined = CreateAdditionalClient();
        await AuthorizeGuestAsync(rejoined, table.AccessCode);
        var restored = System.Text.Json.JsonSerializer.Deserialize<CreateOrderRequest>(savedRequest);
        Assert.NotNull(restored);
        using var retry = await rejoined.PostAsJsonAsync("/api/guest/orders", restored);
        Assert.Equal(original.Id, (await ReadAsync<OrderResponseDto>(retry)).Id);
        var orders = await GetAsync<List<OrderResponseDto>>(rejoined, "/api/guest/orders");
        Assert.Equal(original.Id, Assert.Single(orders).Id);
    }

    [Fact]
    public async Task ParallelRetries_WithSameRequestId_CreateOnlyOneOrder()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        using var secondGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await AuthorizeGuestAsync(secondGuest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        var body = new { requestId = Guid.NewGuid(), items = new[] { new { menuItemId = item.Id, quantity = 1 } } };
        var firstTask = guest.PostAsJsonAsync("/api/guest/orders", body);
        var secondTask = secondGuest.PostAsJsonAsync("/api/guest/orders", body);
        await Task.WhenAll(firstTask, secondTask);
        using var first = await firstTask;
        using var second = await secondTask;
        Assert.Equal((await ReadAsync<OrderResponseDto>(first)).Id, (await ReadAsync<OrderResponseDto>(second)).Id);
        Assert.Single(await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders"));
    }

    [Fact]
    public async Task Orders_AreReturnedInSubmissionOrder()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        var first = await SubmitOrderAsync(guest, item.Id);
        var second = await SubmitOrderAsync(guest, item.Id);
        var third = await SubmitOrderAsync(guest, item.Id);
        var expected = new[] { first.Id, second.Id, third.Id };
        var guestOrders = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
        var staffOrders = await GetAsync<List<StaffOrderResponseDto>>(staff, "/api/staff/orders");
        Assert.Equal(expected, guestOrders.Select(order => order.Id));
        Assert.Equal(expected, staffOrders.Select(order => order.Id));
    }
}
