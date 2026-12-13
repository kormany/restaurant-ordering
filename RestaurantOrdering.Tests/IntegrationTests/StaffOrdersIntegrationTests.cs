
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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

        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return json.RootElement.GetProperty("id").GetInt32();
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

        await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.GetAsync("/api/staff/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetStaffOrders_WithStatusFilter_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        using var response = await client.GetAsync(
            "/api/staff/orders?status=Submitted");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
    }

    [Fact]
    public async Task UpdateOrderStatus_PreparedToServed_ReturnsOk()
    {
        using var client = await CreateClientAsync();

        var orderId = await CreateGuestOrderAsync(client);
        await AuthorizeStaffAsync(client);

        await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Accepted" });

        await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Prepared" });

        using var response = await client.PutAsJsonAsync(
            $"/api/staff/orders/{orderId}/status",
            new { status = "Served" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
}
