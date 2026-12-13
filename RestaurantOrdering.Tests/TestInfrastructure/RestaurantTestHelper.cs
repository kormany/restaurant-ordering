using System.Net.Http.Json;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Tests.TestInfrastructure;

public static class RestaurantTestHelper
{
    public static async Task<(int TableId, string AccessCode)> GetFirstTableAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/Tables");
        response.EnsureSuccessStatusCode();
        var tables = await response.Content.ReadFromJsonAsync<List<RestaurantTableDto>>();
        Assert.NotNull(tables);
        Assert.NotEmpty(tables);
        var table = tables[0];
        return (table.Id, table.AccessCode);
    }

    public static async Task OpenTableAsync(HttpClient client, int tableId)
    {
        using var response = await client.PostAsJsonAsync("/api/Tables/open",
            new { restaurantTableId = tableId });
        response.EnsureSuccessStatusCode();
    }

    public static async Task<int> GetFirstMenuItemIdAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/Menu");
        response.EnsureSuccessStatusCode();
        var categories = await response.Content.ReadFromJsonAsync<List<MenuCategoryDto>>();
        Assert.NotNull(categories);
        return categories.SelectMany(category => category.Items).First().Id;
    }
}
