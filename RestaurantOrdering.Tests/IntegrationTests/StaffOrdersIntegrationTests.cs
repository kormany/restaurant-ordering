using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Net;
using System.Net.Http.Json;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.IntegrationTests;

public class StaffOrdersIntegrationTests : IntegrationTestBase
{
    public StaffOrdersIntegrationTests(
        CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private async Task<int> CreateGuestOrderAsync(HttpClient client)
    {
        await AuthorizeStaffAsync(client);

        var table = await RestaurantTestHelper.GetFirstTableAsync(client);

        await RestaurantTestHelper.OpenTableAsync(
            client, table.TableId);

        await AuthorizeGuestAsync(client, table.AccessCode);

        var menuItemId =
            await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);

        using var response = await client.PostAsJsonAsync(
            "/api/guest/orders",
            new
            {
                items = new[]
                {
                    new
                    {
                        menuItemId,
                        quantity = 1,
                        note = "Teszt megjegyzés"
                    }
                }
            });

        return (await ReadAsync<OrderResponseDto>(response)).Id;
    }

    [Fact]
    public async Task GetStaffOrders_WithoutToken_ReturnsUnauthorized()
    {
        using var client = await CreateClientAsync();

        using var response = await client.GetAsync("/api/staff/orders");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetStaffOrders_AsStaff_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var id = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.GetAsync("/api/staff/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = Assert.Single(await ReadAsync<List<StaffOrderResponseDto>>(response));
        Assert.Equal(id, order.Id);
        Assert.Equal("Submitted", order.Status);
        Assert.Equal("Teszt megjegyzés", Assert.Single(order.Items).Note);
        Assert.False(string.IsNullOrWhiteSpace(order.TableName));
    }

    [Fact]
    public async Task GetStaffOrders_WithStatusFilter_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var acceptedId = await CreateGuestOrderAsync(client);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(client);
        var submitted = await SubmitOrderAsync(client, itemId);
        await AuthorizeStaffAsync(client);
        await SetStatusAsync(client, acceptedId, "Accepted");

        using var response = await client.GetAsync(
            "/api/staff/orders?status=Submitted");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = Assert.Single(await ReadAsync<List<StaffOrderResponseDto>>(response));
        Assert.Equal(submitted.Id, order.Id);
        Assert.Equal("Submitted", order.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_SubmittedToAccepted_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new
            {
                status = "Accepted",
                rejectionReason = (string?)null
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(client, "/api/staff/orders"));
        Assert.Equal(orderId, order.Id);
        Assert.Equal("Accepted", order.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_AcceptedToPrepared_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var accepted = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Accepted" });

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        using var prepared = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Prepared" });

        Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);
        var order = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(client, "/api/staff/orders"));
        Assert.Equal(orderId, order.Id);
        Assert.Equal("Prepared", order.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_PreparedToServed_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        await SetStatusAsync(client, orderId, "Accepted");
        await SetStatusAsync(client, orderId, "Prepared");

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Served" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(client, "/api/staff/orders"));
        Assert.Equal(orderId, order.Id);
        Assert.Equal("Served", order.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_SubmittedToRejected_WithReason_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new
            {
                status = "Rejected",
                rejectionReason = "A konyha jelenleg nem tudja elkészíteni."
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(client, "/api/staff/orders"));
        Assert.Equal(orderId, order.Id);
        Assert.Equal("Rejected", order.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_RejectedWithoutReason_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new
            {
                status = "Rejected",
                rejectionReason = ""
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateOrderStatus_SkippingTransition_ReturnsConflict()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Served" });

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateOrderStatus_WithUnknownOrder_ReturnsNotFound()
    {
        using var client = await CreateClientAsync();
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            "/api/staff/orders/99999/status",
            new { status = "Accepted" });

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateOrderStatus_WithInvalidStatus_ReturnsBadRequest()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "UnknownStatus" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task ParallelAcceptAndReject_OnlyOneSucceeds()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        using var created = await guest.PostAsJsonAsync("/api/guest/orders", new { items = new[] { new { menuItemId = itemId, quantity = 1 } } });
        var id = (await ReadAsync<OrderResponseDto>(created)).Id;
        using var otherStaff = CreateAdditionalClient();
        await AuthorizeStaffAsync(otherStaff);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var acceptTask = Task.Run(async () =>
        {
            await start.Task;
            return await staff.PutAsJsonAsync($"/api/staff/orders/{id}/status", new { status = "Accepted" });
        });
        var rejectTask = Task.Run(async () =>
        {
            await start.Task;
            return await otherStaff.PutAsJsonAsync($"/api/staff/orders/{id}/status", new { status = "Rejected", rejectionReason = "Teszt" });
        });
        start.SetResult(true);
        await Task.WhenAll(acceptTask, rejectTask);
        using var accept = await acceptTask;
        using var reject = await rejectTask;
        Assert.True((accept.StatusCode == HttpStatusCode.OK && reject.StatusCode == HttpStatusCode.Conflict) ||
            (reject.StatusCode == HttpStatusCode.OK && accept.StatusCode == HttpStatusCode.Conflict));
        var persisted = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(staff, "/api/staff/orders"));
        Assert.Equal(id, persisted.Id);
        Assert.Equal(accept.StatusCode == HttpStatusCode.OK ? "Accepted" : "Rejected", persisted.Status);
    }

    [Fact]
    public async Task UpdateOrderStatus_BackwardTransition_ReturnsConflict()
    {
        using var staff = await CreateClientAsync();
        var id = await CreateGuestOrderAsync(staff);
        await AuthorizeStaffAsync(staff);
        await SetStatusAsync(staff, id, "Accepted");
        await SetStatusAsync(staff, id, "Prepared");
        using var response = await staff.PutAsJsonAsync($"/api/staff/orders/{id}/status", new { status = "Accepted" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var order = Assert.Single(await GetAsync<List<StaffOrderResponseDto>>(staff, "/api/staff/orders"));
        Assert.Equal("Prepared", order.Status);
    }

}
