
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            JsonValueKind.Array,
            json.RootElement.ValueKind);

        Assert.NotEmpty(json.RootElement.EnumerateArray());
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

        createResponse.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await createResponse.Content.ReadAsStringAsync());

        var id = json.RootElement.GetProperty("id").GetInt32();

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/menu/{id}",
            new
            {
                name = "Módosított étel",
                description = "Új leírás",
                price = 2000,
                menuCategoryId = 1,
                isAvailable = true
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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

        createResponse.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await createResponse.Content.ReadAsStringAsync());

        var id = json.RootElement.GetProperty("id").GetInt32();

        using var response = await client.PatchAsJsonAsync(
            $"/api/staff/menu/{id}/availability",
            new { isAvailable = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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

        createResponse.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await createResponse.Content.ReadAsStringAsync());

        var id = json.RootElement.GetProperty("id").GetInt32();

        using var response = await client.DeleteAsync(
            $"/api/staff/menu/{id}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);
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

        createResponse.EnsureSuccessStatusCode();

        using var createdJson = JsonDocument.Parse(
            await createResponse.Content.ReadAsStringAsync());

        var id = createdJson.RootElement
            .GetProperty("id").GetInt32();

        using var availabilityResponse = await client.PatchAsJsonAsync(
            $"/api/staff/menu/{id}/availability",
            new { isAvailable = false });

        Assert.Equal(HttpStatusCode.OK, availabilityResponse.StatusCode);

        using var menuResponse = await client.GetAsync("/api/Menu");
        menuResponse.EnsureSuccessStatusCode();

        var menu = await menuResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain(
            "Nem elérhető tesztétel", menu);
    }
}
