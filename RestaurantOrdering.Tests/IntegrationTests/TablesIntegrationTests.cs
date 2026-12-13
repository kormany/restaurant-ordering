using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Net;
using System.Net.Http.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class TablesIntegrationTests : IntegrationTestBase
{
    public TablesIntegrationTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task GetTables_WithoutToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/Tables");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetTables_AsStaff_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.GetAsync("/api/Tables");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tables = await ReadAsync<List<RestaurantTableDto>>(response);
        Assert.True(tables.Count >= 2);
        Assert.All(tables, table => Assert.False(table.IsOpen));
    }

    [Fact]
    public async Task CreateTable_WithValidName_ReturnsCreated()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name = "Integrációs tesztasztal" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync<RestaurantTableDto>(response);
        var table = Assert.Single(await GetAsync<List<RestaurantTableDto>>(client, "/api/Tables"), table => table.Id == created.Id);
        Assert.Equal("Integrációs tesztasztal", table.Name);
        Assert.False(table.IsOpen);
        Assert.Equal(0m, table.CurrentSessionTotal);
    }

    [Fact]
    public async Task CreateTable_WithEmptyName_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name = "" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateTable_WithDuplicateName_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        const string name = "Duplikált tesztasztal";

        using var first = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var second = await client.PostAsJsonAsync(
            "/api/Tables",
            new { name });

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WithValidTable_ReturnsOk()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(await GetAsync<List<RestaurantTableDto>>(client, "/api/Tables"), item => item.Id == table.TableId);
        Assert.True(stored.IsOpen);
    }

    [Fact]
    public async Task OpenTable_WhenAlreadyOpen_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var first = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = table.TableId });

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WithUnknownTable_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/Tables/open",
            new { restaurantTableId = 99999 });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task CloseTable_WithoutOpenSession_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        using var response = await client.PostAsync($"/api/Tables/{table.TableId}/close?sessionId=1", null);

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task CloseTable_WithEmptySession_ReturnsNoContent()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        using var response = await client.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(client, table.TableId)}", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var stored = Assert.Single(await GetAsync<List<RestaurantTableDto>>(client, "/api/Tables"), item => item.Id == table.TableId);
        Assert.False(stored.IsOpen);
    }

    [Fact]
    public async Task CloseTable_WithUnservedOrder_ReturnsConflict()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(client, table.TableId);
        await AuthorizeGuestAsync(client, table.AccessCode);

        var menuItemId =
            await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);

        using var orderResponse = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                new
                {
                    menuItemId,
                    quantity = 1,
                    note = ""
                }
                }
            });

        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);

        await AuthorizeStaffAsync(client);

        using var closeResponse = await client.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(client, table.TableId)}", null);

        Assert.Equal(
            HttpStatusCode.Conflict,
            closeResponse.StatusCode);
    }

    [Fact]
    public async Task NewAndSeededTables_HaveUniqueValidCodes()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);
        using var created = await client.PostAsJsonAsync("/api/Tables", new { name = "Tesztasztal" });
        created.EnsureSuccessStatusCode();
        using var response = await client.GetAsync("/api/Tables");
        var tables = await ReadAsync<List<RestaurantTableDto>>(response);
        var codes = tables.Select(table => table.AccessCode).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-PR-Z0-689]{10}$", code));
    }

    [Fact]
    public async Task ParallelOrderAndClose_OnlyOneSucceeds()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        var expectedSessionId = await CurrentSessionIdAsync(staff, table.TableId);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var orderTask = Task.Run(async () =>
        {
            await start.Task;
            return await guest.PostAsJsonAsync("/api/guest/orders", new { items = new[] { new { menuItemId = itemId, quantity = 1 } } });
        });
        var closeTask = Task.Run(async () =>
        {
            await start.Task;
            return await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={expectedSessionId}", null);
        });
        start.SetResult(true);
        await Task.WhenAll(orderTask, closeTask);
        using var order = await orderTask;
        using var close = await closeTask;
        Assert.True((order.StatusCode == HttpStatusCode.Created && close.StatusCode == HttpStatusCode.Conflict) ||
            (order.StatusCode == HttpStatusCode.Conflict && close.StatusCode == HttpStatusCode.NoContent));
        var stored = Assert.Single(await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables"), item => item.Id == table.TableId);
        var orders = await GetAsync<List<StaffOrderResponseDto>>(staff, "/api/staff/orders");
        if (order.StatusCode == HttpStatusCode.Created)
        {
            Assert.True(stored.IsOpen);
            Assert.Single(orders);
        }
        else
        {
            Assert.False(stored.IsOpen);
            Assert.Empty(orders);
        }
    }

    [Theory]
    [InlineData("Served")]
    [InlineData("Rejected")]
    public async Task CloseTable_WithCompletedOrder_ClosesSession(string status)
    {
        // Arrange
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        var order = await SubmitOrderAsync(guest, itemId);
        if (status == "Served")
        {
            await SetStatusAsync(staff, order.Id, "Accepted");
            await SetStatusAsync(staff, order.Id, "Prepared");
            await SetStatusAsync(staff, order.Id, "Served");
        }
        else
        {
            await SetStatusAsync(staff, order.Id, "Rejected", "Elfogyott");
        }

        // Act
        using var closed = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={await CurrentSessionIdAsync(staff, table.TableId)}", null);
        // Assert
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);
        var stored = Assert.Single(await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables"), row => row.Id == table.TableId);
        Assert.False(stored.IsOpen);
        Assert.Equal(0m, stored.CurrentSessionTotal);
        using var orders = await guest.GetAsync("/api/guest/orders");
        Assert.Equal(HttpStatusCode.Conflict, orders.StatusCode);
    }

    [Fact]
    public async Task OpenTable_WithoutTableId_ReturnsBadRequest()
    {
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        using var response = await staff.PostAsJsonAsync("/api/Tables/open", new Dictionary<string, object>());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ParallelOpenTable_OnlyOneSessionIsCreated()
    {
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        using var otherStaff = CreateAdditionalClient();
        await AuthorizeStaffAsync(otherStaff);
        var table = await RestaurantTestHelper.GetFirstTableAsync(staff);
        var body = new { restaurantTableId = table.TableId };
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstTask = Task.Run(async () =>
        {
            await start.Task;
            return await staff.PostAsJsonAsync("/api/Tables/open", body);
        });
        var secondTask = Task.Run(async () =>
        {
            await start.Task;
            return await otherStaff.PostAsJsonAsync("/api/Tables/open", body);
        });
        start.SetResult(true);
        await Task.WhenAll(firstTask, secondTask);
        using var first = await firstTask;
        using var second = await secondTask;
        Assert.True((first.StatusCode == HttpStatusCode.OK && second.StatusCode == HttpStatusCode.Conflict) ||
            (second.StatusCode == HttpStatusCode.OK && first.StatusCode == HttpStatusCode.Conflict));
        var session = await ReadAsync<TableSessionResponse>(first.StatusCode == HttpStatusCode.OK ? first : second);
        using var guest = CreateAdditionalClient();
        using var joined = await guest.PostAsJsonAsync("/api/guest/sessions/join", new { accessCode = table.AccessCode });
        Assert.Equal(session.SessionId, (await ReadAsync<GuestSessionJoinResponse>(joined)).SessionId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(db.TableSessions.Where(row => row.RestaurantTableId == table.TableId));
    }

    [Fact]
    public async Task CloseTable_WithPreviousSessionId_LeavesNewSessionOpen()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        var previousId = await CurrentSessionIdAsync(staff, table.TableId);
        using var first = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={previousId}", null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        var currentId = await CurrentSessionIdAsync(staff, table.TableId);
        Assert.NotEqual(previousId, currentId);

        using var stale = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={previousId}", null);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(currentId, await CurrentSessionIdAsync(staff, table.TableId));
    }

    [Fact]
    public async Task CloseTable_WithoutSessionId_ReturnsBadRequest()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var response = await staff.PostAsync($"/api/Tables/{table.TableId}/close", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await CurrentSessionIdAsync(staff, table.TableId) > 0);
    }
}
