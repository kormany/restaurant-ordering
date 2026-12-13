using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class BackendRegressionTests : IntegrationTestBase
{
    public BackendRegressionTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task StaffMenu_IncludesUnavailableButNotDeletedItems()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);
        var id = await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);
        using var unavailable = await client.PatchAsJsonAsync($"/api/staff/menu/{id}/availability", new { isAvailable = false });
        unavailable.EnsureSuccessStatusCode();
        using var staff = await client.GetAsync("/api/staff/menu");
        using var guest = await client.GetAsync("/api/Menu");
        Assert.Contains(id, await ReadMenuIdsAsync(staff));
        Assert.DoesNotContain(id, await ReadMenuIdsAsync(guest));
        using var deleted = await client.DeleteAsync($"/api/staff/menu/{id}");
        deleted.EnsureSuccessStatusCode();
        using var after = await client.GetAsync("/api/staff/menu");
        Assert.DoesNotContain(id, await ReadMenuIdsAsync(after));
    }

    [Fact]
    public async Task StaffMenu_GuestCannotAccess()
    {
        using var client = await CreateClientAsync();
        var table = await RestaurantTestHelper.OpenFirstTableAsync(client);
        await AuthorizeGuestAsync(client, table.AccessCode);
        using var response = await client.GetAsync("/api/staff/menu");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Order_NullItem_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        var table = await RestaurantTestHelper.OpenFirstTableAsync(client);
        await AuthorizeGuestAsync(client, table.AccessCode);
        using var response = await client.PostAsJsonAsync("/api/guest/orders", new { items = new object?[] { null } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SeedMenu_ContainsSeveralItemsPerCategoryAndRequiredDessert()
    {
        using var client = await CreateClientAsync();
        using var response = await client.GetAsync("/api/Menu");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var categories = document.RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(categories);
        Assert.All(categories, category => Assert.True(category.GetProperty("items").GetArrayLength() >= 2));
        var dessert = categories.Single(category => category.GetProperty("name").GetString() == "Desszertek");
        Assert.Contains(dessert.GetProperty("items").EnumerateArray(), item =>
            item.GetProperty("name").GetString() == "Somlói galuska (fél adag)" && item.GetProperty("price").GetDecimal() == 1290m);
    }

    [Fact]
    public async Task NewAndSeededTables_HaveUniqueValidCodes()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);
        using var created = await client.PostAsJsonAsync("/api/Tables", new { name = "Tesztasztal" });
        created.EnsureSuccessStatusCode();
        using var response = await client.GetAsync("/api/Tables");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var codes = document.RootElement.EnumerateArray().Select(table => table.GetProperty("accessCode").GetString()!).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-PR-Z0-689]{10}$", code));
    }

    [Fact]
    public async Task OldToken_CannotReadAfterReopeningTable()
    {
        using var staff = await CreateClientAsync();
        var table = await RestaurantTestHelper.OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        using var closed = await staff.PostAsync($"/api/Tables/{table.TableId}/close", null);
        closed.EnsureSuccessStatusCode();
        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        using var response = await guest.GetAsync("/api/guest/orders");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ParallelOrderAndClose_OnlyOneSucceeds()
    {
        using var staff = await CreateClientAsync();
        var table = await RestaurantTestHelper.OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        var orderTask = Task.Run(() => guest.PostAsJsonAsync("/api/guest/orders", new { items = new[] { new { menuItemId = itemId, quantity = 1 } } }));
        var closeTask = Task.Run(() => staff.PostAsync($"/api/Tables/{table.TableId}/close", null));
        await Task.WhenAll(orderTask, closeTask);
        using var order = await orderTask;
        using var close = await closeTask;
        Assert.True((order.StatusCode == HttpStatusCode.Created && close.StatusCode == HttpStatusCode.Conflict) ||
            (order.StatusCode == HttpStatusCode.Conflict && close.StatusCode == HttpStatusCode.OK));
    }

    [Fact]
    public async Task ParallelAcceptAndReject_OnlyOneSucceeds()
    {
        using var staff = await CreateClientAsync();
        var table = await RestaurantTestHelper.OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        using var created = await guest.PostAsJsonAsync("/api/guest/orders", new { items = new[] { new { menuItemId = itemId, quantity = 1 } } });
        created.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = document.RootElement.GetProperty("id").GetInt32();
        using var otherStaff = CreateAdditionalClient();
        await AuthorizeStaffAsync(otherStaff);
        var acceptTask = Task.Run(() => staff.PutAsJsonAsync($"/api/staff/orders/{id}/status", new { status = "Accepted" }));
        var rejectTask = Task.Run(() => otherStaff.PutAsJsonAsync($"/api/staff/orders/{id}/status", new { status = "Rejected", rejectionReason = "Teszt" }));
        await Task.WhenAll(acceptTask, rejectTask);
        using var accept = await acceptTask;
        using var reject = await rejectTask;
        Assert.True((accept.StatusCode == HttpStatusCode.OK && reject.StatusCode == HttpStatusCode.Conflict) ||
            (reject.StatusCode == HttpStatusCode.OK && accept.StatusCode == HttpStatusCode.Conflict));
    }

    private HttpClient CreateAdditionalClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost")
    });

    private static async Task<List<int>> ReadMenuIdsAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray()
            .SelectMany(category => category.GetProperty("items").EnumerateArray())
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
    }
}
