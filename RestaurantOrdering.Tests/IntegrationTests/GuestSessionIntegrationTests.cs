using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Net;
using System.Net.Http.Json;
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

        var joined = await ReadAsync<GuestSessionJoinResponse>(response);
        Assert.False(string.IsNullOrWhiteSpace(joined.Token));
        Assert.Equal(table.TableId, joined.RestaurantTableId);
        Assert.True(joined.SessionId > 0);
        Assert.True(joined.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Join_WithInvalidAccessCode_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = "QQQQQQQQQQ" });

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

        using var closeResponse = await client.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(client, table.TableId)}", null);

        Assert.Equal(HttpStatusCode.NoContent, closeResponse.StatusCode);

        using var joinResponse = await client.PostAsJsonAsync(
            "/api/guest/sessions/join",
            new { accessCode = table.AccessCode });

        Assert.Equal(
            HttpStatusCode.NotFound,
            joinResponse.StatusCode);
    }

    [Fact]
    public async Task OldToken_CannotReadAfterReopeningTable()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        using var closed = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(staff, table.TableId)}", null);
        closed.EnsureSuccessStatusCode();
        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        using var response = await guest.GetAsync("/api/guest/orders");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Guests_ShareOnlyOrdersFromTheirOwnSession()
    {
        // Arrange
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        var tables = await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables");
        var firstTable = tables[0];
        var secondTable = tables[1];
        await RestaurantTestHelper.OpenTableAsync(staff, firstTable.Id);
        await RestaurantTestHelper.OpenTableAsync(staff, secondTable.Id);
        using var firstGuest = CreateAdditionalClient();
        using var otherGuest = CreateAdditionalClient();
        using var differentGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(firstGuest, firstTable.AccessCode);
        await AuthorizeGuestAsync(otherGuest, firstTable.AccessCode);
        await AuthorizeGuestAsync(differentGuest, secondTable.AccessCode);
        var item = (await GetMenuItemsAsync(firstGuest))[0];

        // Act
        var first = await SubmitOrderAsync(firstGuest, item.Id, 2);
        var second = await SubmitOrderAsync(otherGuest, item.Id, 3);
        var unrelated = await SubmitOrderAsync(differentGuest, item.Id, 1);

        // Assert
        foreach (var guest in new[] { firstGuest, otherGuest })
        {
            var orders = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
            Assert.Equal(new[] { first.Id, second.Id }, orders.Select(order => order.Id).OrderBy(id => id).ToArray());
            var summary = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
            Assert.Equal(2, summary.OrderCount);
            Assert.Equal(item.Price * 5, summary.TotalAmount);
        }
        var otherOrders = await GetAsync<List<OrderResponseDto>>(differentGuest, "/api/guest/orders");
        Assert.Equal(unrelated.Id, Assert.Single(otherOrders).Id);
    }

    [Fact]
    public async Task OldToken_CannotOrderAfterClosingOrReopeningTable()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var oldGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(oldGuest, table.AccessCode);
        var menuItemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(oldGuest);
        var body = new { items = new[] { new { menuItemId, quantity = 1 } } };
        using var closed = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(staff, table.TableId)}", null);
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);
        using var before = await oldGuest.PostAsJsonAsync("/api/guest/orders", body);
        Assert.Equal(HttpStatusCode.Conflict, before.StatusCode);

        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        using var after = await oldGuest.PostAsJsonAsync("/api/guest/orders", body);
        Assert.Equal(HttpStatusCode.Conflict, after.StatusCode);
        using var summary = await oldGuest.GetAsync("/api/guest/orders/session-summary");
        Assert.Equal(HttpStatusCode.Conflict, summary.StatusCode);

        using var newGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(newGuest, table.AccessCode);
        Assert.Empty(await GetAsync<List<OrderResponseDto>>(newGuest, "/api/guest/orders"));
        var created = await SubmitOrderAsync(newGuest, menuItemId);
        Assert.Equal(created.Id, Assert.Single(await GetAsync<List<OrderResponseDto>>(newGuest, "/api/guest/orders")).Id);
    }

}
