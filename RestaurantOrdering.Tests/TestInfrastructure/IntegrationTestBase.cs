
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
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
        await Factory.ResetDatabaseAsync();
        return CreateAdditionalClient();
    }

    protected HttpClient CreateAdditionalClient() => Factory.CreateClient(
        new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(result);
        return result;
    }

    protected static async Task<T> GetAsync<T>(HttpClient client, string path)
        where T : class
    {
        using var response = await client.GetAsync(path);
        return await ReadAsync<T>(response);
    }

    protected static async Task<OrderResponseDto> SubmitOrderAsync(
        HttpClient guest, int menuItemId, int quantity = 1, string? note = null)
    {
        using var response = await guest.PostAsJsonAsync("/api/guest/orders",
            new { items = new[] { new { menuItemId, quantity, note } } });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<OrderResponseDto>(response);
    }

    protected static async Task SetStatusAsync(HttpClient staff, int id,
        string status, string? rejectionReason = null)
    {
        using var response = await staff.PutAsJsonAsync($"/api/staff/orders/{id}/status",
            new { status, rejectionReason });
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var order = await ReadAsync<StaffOrderResponseDto>(response);
        Assert.Equal(id, order.Id);
        Assert.Equal(status, order.Status);
    }

    protected static async Task<List<MenuItemDto>> GetMenuItemsAsync(
        HttpClient client, bool staff = false)
    {
        var categories = await GetAsync<List<MenuCategoryDto>>(client,
            staff ? "/api/staff/menu" : "/api/Menu");
        return categories.SelectMany(category => category.Items).ToList();
    }

    protected async Task<(int TableId, string AccessCode)> OpenFirstTableAsync(HttpClient staff)
    {
        await AuthorizeStaffAsync(staff);
        var table = await RestaurantTestHelper.GetFirstTableAsync(staff);
        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        return table;
    }

    protected static async Task<int> CurrentSessionIdAsync(HttpClient staff, int tableId)
    {
        var tables = await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables");
        var table = Assert.Single(tables, item => item.Id == tableId);
        return table.CurrentSessionId ?? throw new InvalidOperationException("The test table has no open session.");
    }

    protected async Task<string> LoginAsStaffAsync(
        HttpClient client, string email = "staff1@restaurant.local")
    {
        using var response = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                email,
                password = "Restaurant123!"
            });

        var login = await ReadAsync<StaffLoginResponse>(response);
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        return login.Token;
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

        var session = await ReadAsync<GuestSessionJoinResponse>(response);
        Assert.False(string.IsNullOrWhiteSpace(session.Token));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.Token);
    }
}
