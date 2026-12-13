using System.Net;
using System.Net.Http.Json;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class BonusIntegrationTests(CustomWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task WaiterCall_IsSharedAndCanBeAcknowledgedOnlyOnce()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        using var otherGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await AuthorizeGuestAsync(otherGuest, table.AccessCode);
        using var created = await guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Question" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var call = await ReadAsync<WaiterCallDto>(created);
        using var duplicate = await otherGuest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Bill" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(call.Id, Assert.Single(await GetAsync<List<WaiterCallDto>>(otherGuest, "/api/guest/waiter-calls")).Id);
        Assert.Equal(call.Id, Assert.Single(await GetAsync<List<WaiterCallDto>>(staff, "/api/staff/waiter-calls")).Id);
        var path = $"/api/staff/waiter-calls/{call.SessionId}/{call.Id}/acknowledge";
        using var ack = await staff.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        Assert.NotNull(Assert.Single(await GetAsync<List<WaiterCallDto>>(guest, "/api/guest/waiter-calls")).AcknowledgedAt);
        Assert.Empty(await GetAsync<List<WaiterCallDto>>(staff, "/api/staff/waiter-calls"));
        using var next = await guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Bill" });
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);
        using var stale = await staff.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task WaiterCall_RejectsUnauthorizedAndClosedSession()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        using var forbidden = await guest.GetAsync("/api/staff/waiter-calls");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var bad = await guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using var created = await guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Bill" });
        var call = await ReadAsync<WaiterCallDto>(created);
        using var close = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={call.SessionId}", null);
        Assert.Equal(HttpStatusCode.NoContent, close.StatusCode);
        Assert.Empty(await GetAsync<List<WaiterCallDto>>(staff, "/api/staff/waiter-calls"));
        using var old = await guest.GetAsync("/api/guest/waiter-calls");
        Assert.Equal(HttpStatusCode.Conflict, old.StatusCode);
        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        using var newer = CreateAdditionalClient();
        await AuthorizeGuestAsync(newer, table.AccessCode);
        Assert.Empty(await GetAsync<List<WaiterCallDto>>(newer, "/api/guest/waiter-calls"));
    }

    [Fact]
    public async Task WaiterCall_ConcurrentGuestsCanCreateOnlyOneActiveCall()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        using var secondGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await AuthorizeGuestAsync(secondGuest, table.AccessCode);
        var firstTask = guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Question" });
        var secondTask = secondGuest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Bill" });
        using var first = await firstTask;
        using var second = await secondTask;
        Assert.Single(new[] { first, second }, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(new[] { first, second }, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(await GetAsync<List<WaiterCallDto>>(staff, "/api/staff/waiter-calls"));
    }

    [Fact]
    public async Task MenuMetadata_IsValidatedAndReturnedToGuests()
    {
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        var categories = await GetAsync<List<MenuCategoryDto>>(staff, "/api/staff/menu");
        var category = categories[0];
        using var created = await staff.PostAsJsonAsync("/api/staff/menu", new { name = "Metadata test", price = 1000, menuCategoryId = category.Id, allergens = 16383, tags = 7 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await ReadAsync<MenuItemDto>(created);
        Assert.Equal(16383, item.Allergens);
        Assert.Equal(7, item.Tags);
        var publicItem = Assert.Single(await GetMenuItemsAsync(staff), x => x.Id == item.Id);
        Assert.Equal(16383, publicItem.Allergens);
        Assert.Equal(7, publicItem.Tags);
        using var invalid = await staff.PostAsJsonAsync("/api/staff/menu", new { name = "Invalid mask", price = 1000, menuCategoryId = category.Id, allergens = 16384, tags = 8 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var updated = await staff.PutAsJsonAsync($"/api/staff/menu/{item.Id}", new { name = item.Name, price = 1000, menuCategoryId = category.Id, allergens = 1, tags = 2, version = item.Version, isAvailable = true });
        var changed = await ReadAsync<MenuItemDto>(updated);
        Assert.Equal(1, changed.Allergens);
        Assert.Equal(2, changed.Tags);
    }
}
