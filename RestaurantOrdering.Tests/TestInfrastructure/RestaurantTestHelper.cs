
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace RestaurantOrdering.Tests.TestInfrastructure;

public static class RestaurantTestHelper
{
    public static async Task<(int TableId, string AccessCode)>
        GetFirstTableAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/Tables");
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var table = json.RootElement[0];

        return (
            table.GetProperty("id").GetInt32(),
            table.GetProperty("accessCode").GetString()!
        );
    }

    public static async Task OpenTableAsync(
        HttpClient client,
        int tableId)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = tableId });

        response.EnsureSuccessStatusCode();
    }

    public static async Task<(int TableId, string AccessCode)>
        OpenFirstTableAsync(HttpClient client)
    {
        await AuthorizeStaffIfNeededAsync(client);

        var table = await GetFirstTableAsync(client);
        await OpenTableAsync(client, table.TableId);

        return table;
    }

    private static async Task AuthorizeStaffIfNeededAsync(
        HttpClient client)
    {
        if (client.DefaultRequestHeaders.Authorization is null)
        {
            using var response = await client.PostAsJsonAsync(
                "/api/Auth/login",
                new
                {
                    email = "staff1@restaurant.local",
                    password = "Restaurant123!"
                });

            response.EnsureSuccessStatusCode();

            using var json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            var token = json.RootElement
                .GetProperty("token")
                .GetString();

            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer", token);
        }
    }


    public static async Task<int> GetFirstMenuItemIdAsync(
        HttpClient client)
    {
        using var response = await client.GetAsync("/api/Menu");
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        foreach (var category in json.RootElement.EnumerateArray())
        {
            if (category.TryGetProperty("items", out var items) &&
                items.GetArrayLength() > 0)
            {
                return items[0].GetProperty("id").GetInt32();
            }
        }

        throw new InvalidOperationException(
            "No available menu items in the test database.");
    }

}
