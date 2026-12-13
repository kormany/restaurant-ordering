using RestaurantOrdering.Shared.DTOs.Guest;
using System.Net;
using System.Net.Http.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class MenuIntegrationTests : IntegrationTestBase
{
    public MenuIntegrationTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task GuestMenu_WithoutAuthentication_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/Menu");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GuestMenu_ReturnsCategories()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/Menu");
        var categories = await ReadAsync<List<MenuCategoryDto>>(response);
        Assert.NotEmpty(categories);
        Assert.All(categories, category =>
        {
            Assert.False(string.IsNullOrWhiteSpace(category.Name));
            Assert.All(category.Items, item =>
            {
                Assert.True(item.Price > 0);
                Assert.True(item.IsAvailable);
                Assert.False(string.IsNullOrWhiteSpace(item.Name));
            });
        });
    }

    [Fact]
    public async Task StaffMenu_WithoutToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Teszt étel",
                description = "Teszt leírás",
                price = 1000,
                menuCategoryId = 1
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateMenuItem_WithValidData_ReturnsCreated()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Teszt étel",
                description = "Integrációs teszt",
                price = 1500,
                menuCategoryId = 1
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync<MenuItemDto>(response);
        var items = await GetMenuItemsAsync(client);
        var item = Assert.Single(items, item => item.Id == created.Id);
        Assert.Equal("Teszt étel", item.Name);
        Assert.Equal("Integrációs teszt", item.Description);
        Assert.Equal(1500m, item.Price);
        Assert.True(item.IsAvailable);
    }

    [Fact]
    public async Task CreateMenuItem_WithInvalidPrice_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Hibás árú étel",
                description = "Teszt",
                price = 0,
                menuCategoryId = 1
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateMenuItem_WithInvalidCategory_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Teszt étel",
                description = "Teszt",
                price = 1000,
                menuCategoryId = 99999
            });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateMenuItem_WithValidData_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Módosítandó étel",
                description = "Eredeti",
                price = 1000,
                menuCategoryId = 1
            });

        var id = (await ReadAsync<MenuItemDto>(createResponse)).Id;

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/menu/{id}",
            new
            {
                name = "Módosított étel",
                description = "Új leírás",
                price = 2000,
                menuCategoryId = 1,
                isAvailable = true,
                version = 0
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single(await GetMenuItemsAsync(client), item => item.Id == id);
        Assert.Equal("Módosított étel", item.Name);
        Assert.Equal("Új leírás", item.Description);
        Assert.Equal(2000m, item.Price);
        Assert.True(item.IsAvailable);
    }

    [Fact]
    public async Task UpdateMenuItemAvailability_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Elérhetőség teszt",
                description = "Teszt",
                price = 1000,
                menuCategoryId = 1
            });

        var id = (await ReadAsync<MenuItemDto>(createResponse)).Id;

        using var response = await client.PatchAsJsonAsync(
            $"/api/staff/menu/{id}/availability",
            new { isAvailable = false, version = 0 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single(await GetMenuItemsAsync(client, staff: true), item => item.Id == id);
        Assert.False(item.IsAvailable);
        Assert.DoesNotContain(await GetMenuItemsAsync(client), item => item.Id == id);
        using var restored = await client.PatchAsJsonAsync($"/api/staff/menu/{id}/availability", new { isAvailable = true, version = item.Version });
        restored.EnsureSuccessStatusCode();
        Assert.Contains(await GetMenuItemsAsync(client), item => item.Id == id && item.IsAvailable);
    }

    [Fact]
    public async Task DeleteMenuItem_ReturnsNoContent()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Törlendő étel",
                description = "Teszt",
                price = 1000,
                menuCategoryId = 1
            });

        var id = (await ReadAsync<MenuItemDto>(createResponse)).Id;

        using var response = await client.DeleteAsync(
            $"/api/staff/menu/{id}?version=0");

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);
        Assert.DoesNotContain(await GetMenuItemsAsync(client, staff: true), item => item.Id == id);
        Assert.DoesNotContain(await GetMenuItemsAsync(client), item => item.Id == id);
    }

    [Fact]
    public async Task GuestMenu_DoesNotContainUnavailableItem()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/staff/menu",
            new
            {
                name = "Nem elérhető tesztétel",
                description = "Teszt",
                price = 1000,
                menuCategoryId = 1
            });

        var id = (await ReadAsync<MenuItemDto>(createResponse)).Id;

        using var availabilityResponse = await client.PatchAsJsonAsync(
            $"/api/staff/menu/{id}/availability",
            new { isAvailable = false, version = 0 });

        Assert.Equal(HttpStatusCode.OK, availabilityResponse.StatusCode);

        using var menuResponse = await client.GetAsync("/api/Menu");
        menuResponse.EnsureSuccessStatusCode();

        var menu = await ReadAsync<List<MenuCategoryDto>>(menuResponse);
        Assert.DoesNotContain(menu.SelectMany(category => category.Items), item => item.Id == id);
    }

    [Fact]
    public async Task StaffMenu_IncludesUnavailableButNotDeletedItems()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);
        var id = await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);
        using var unavailable = await client.PatchAsJsonAsync($"/api/staff/menu/{id}/availability", new { isAvailable = false, version = 0 });
        unavailable.EnsureSuccessStatusCode();
        using var staff = await client.GetAsync("/api/staff/menu");
        using var guest = await client.GetAsync("/api/Menu");
        Assert.Contains(id, (await ReadAsync<List<MenuCategoryDto>>(staff)).SelectMany(category => category.Items).Select(item => item.Id));
        Assert.DoesNotContain(id, (await ReadAsync<List<MenuCategoryDto>>(guest)).SelectMany(category => category.Items).Select(item => item.Id));
        using var deleted = await client.DeleteAsync($"/api/staff/menu/{id}?version=1");
        deleted.EnsureSuccessStatusCode();
        using var after = await client.GetAsync("/api/staff/menu");
        Assert.DoesNotContain(id, (await ReadAsync<List<MenuCategoryDto>>(after)).SelectMany(category => category.Items).Select(item => item.Id));
    }

    [Fact]
    public async Task StaffMenu_GuestCannotAccess()
    {
        using var client = await CreateClientAsync();
        var table = await OpenFirstTableAsync(client);
        await AuthorizeGuestAsync(client, table.AccessCode);
        using var response = await client.GetAsync("/api/staff/menu");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SeedMenu_ContainsSeveralItemsPerCategoryAndRequiredDessert()
    {
        using var client = await CreateClientAsync();
        using var response = await client.GetAsync("/api/Menu");
        var categories = await ReadAsync<List<MenuCategoryDto>>(response);
        Assert.NotEmpty(categories);
        Assert.All(categories, category => Assert.True(category.Items.Count >= 2));
        var dessert = Assert.Single(categories, category => category.Name == "Desszertek");
        Assert.Contains(dessert.Items, item => item.Name == "Somlói galuska (fél adag)" && item.Price == 1290m);
    }

    [Fact]
    public async Task StaleMenuEdits_DoNotOverwriteNewerChanges()
    {
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        var category = (await GetAsync<List<MenuCategoryDto>>(staff, "/api/staff/menu")).First(row => row.Items.Count > 0);
        var item = category.Items[0];
        using var unavailable = await staff.PatchAsJsonAsync($"/api/staff/menu/{item.Id}/availability",
            new { isAvailable = false, version = item.Version });
        var current = await ReadAsync<MenuItemDto>(unavailable);
        Assert.False(current.IsAvailable);
        Assert.NotEqual(item.Version, current.Version);

        using var staleEdit = await staff.PutAsJsonAsync($"/api/staff/menu/{item.Id}", new
        {
            name = item.Name, description = item.Description, price = (int)item.Price + 100,
            menuCategoryId = category.Id, isAvailable = true, version = item.Version
        });
        using var staleToggle = await staff.PatchAsJsonAsync($"/api/staff/menu/{item.Id}/availability",
            new { isAvailable = true, version = item.Version });
        using var staleDelete = await staff.DeleteAsync($"/api/staff/menu/{item.Id}?version={item.Version}");
        Assert.Equal(HttpStatusCode.Conflict, staleEdit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleToggle.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleDelete.StatusCode);
        var saved = Assert.Single(await GetMenuItemsAsync(staff, staff: true), row => row.Id == item.Id);
        Assert.False(saved.IsAvailable);
        Assert.Equal(item.Price, saved.Price);
        Assert.Equal(current.Version, saved.Version);
    }
}
