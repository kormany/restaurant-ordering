using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.Api.Hubs;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Shared.SignalR;
using RestaurantOrdering.Tests.TestInfrastructure;

namespace RestaurantOrdering.Tests.SignalRTests;

public class RestaurantHubIntegrationTests(CustomWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task WaiterCall_NotifiesStaffAndOnlyAffectedGuestsOnCreateAndAcknowledge()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        var tables = await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables");
        var otherTable = tables.First(entry => entry.Id != table.TableId);
        await RestaurantTestHelper.OpenTableAsync(staff, otherTable.Id);
        using var guest = CreateAdditionalClient();
        using var otherGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await AuthorizeGuestAsync(otherGuest, otherTable.AccessCode);
        await using var staffHub = CreateHub(staff);
        await using var guestHub = CreateHub(guest);
        await using var otherHub = CreateHub(otherGuest);
        var staffEvents = Observe(staffHub, nameof(IRestaurantClient.WaiterCallsChanged));
        var guestEvents = Observe(guestHub, nameof(IRestaurantClient.WaiterCallsChanged));
        var otherEvents = Observe(otherHub, nameof(IRestaurantClient.WaiterCallsChanged));
        await ConnectAsync(staffHub);
        await ConnectAsync(guestHub);
        await ConnectAsync(otherHub);
        using var created = await guest.PostAsJsonAsync("/api/guest/waiter-calls", new { reason = "Bill" });
        var call = await ReadAsync<WaiterCallDto>(created);
        Assert.Equal(call.SessionId, await NextAsync(staffEvents));
        Assert.Equal(call.SessionId, await NextAsync(guestEvents));
        using var ack = await staff.PostAsync($"/api/staff/waiter-calls/{call.SessionId}/{call.Id}/acknowledge", null);
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        Assert.Equal(call.SessionId, await NextAsync(staffEvents));
        Assert.Equal(call.SessionId, await NextAsync(guestEvents));
        await AssertNoNotificationAsync(otherEvents);
    }

    [Fact]
    public async Task OrderCreated_NotifiesAllStaffAndOnlyGuestsOfThatSession()
    {
        // Arrange
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        using var secondStaff = CreateAdditionalClient();
        await AuthorizeStaffAsync(secondStaff);
        var tables = await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables");
        await RestaurantTestHelper.OpenTableAsync(staff, tables[0].Id);
        await RestaurantTestHelper.OpenTableAsync(staff, tables[1].Id);
        using var guest = CreateAdditionalClient();
        using var secondGuest = CreateAdditionalClient();
        using var otherGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, tables[0].AccessCode);
        await AuthorizeGuestAsync(secondGuest, tables[0].AccessCode);
        await AuthorizeGuestAsync(otherGuest, tables[1].AccessCode);
        var session = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
        var otherSession = await GetAsync<GuestSessionSummaryDto>(otherGuest, "/api/guest/orders/session-summary");
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);

        await using var staffHub = CreateHub(staff);
        await using var secondStaffHub = CreateHub(secondStaff);
        await using var guestHub = CreateHub(guest);
        await using var secondGuestHub = CreateHub(secondGuest);
        await using var otherHub = CreateHub(otherGuest);
        var staffEvents = Observe(staffHub, nameof(IRestaurantClient.OrdersChanged));
        var secondStaffEvents = Observe(secondStaffHub, nameof(IRestaurantClient.OrdersChanged));
        var guestEvents = Observe(guestHub, nameof(IRestaurantClient.OrdersChanged));
        var secondGuestEvents = Observe(secondGuestHub, nameof(IRestaurantClient.OrdersChanged));
        var otherEvents = Observe(otherHub, nameof(IRestaurantClient.OrdersChanged));
        foreach (var hub in new[] { staffHub, secondStaffHub, guestHub, secondGuestHub, otherHub })
            await ConnectAsync(hub);

        // Act
        await SubmitOrderAsync(guest, itemId);
        await SubmitOrderAsync(otherGuest, itemId);

        // Assert: the other session's first message must be its own order, not the first session's.
        foreach (var events in new[] { staffEvents, secondStaffEvents })
        {
            Assert.Equal(session.SessionId, await NextAsync(events));
            Assert.Equal(otherSession.SessionId, await NextAsync(events));
        }
        Assert.Equal(session.SessionId, await NextAsync(guestEvents));
        Assert.Equal(session.SessionId, await NextAsync(secondGuestEvents));
        Assert.Equal(otherSession.SessionId, await NextAsync(otherEvents));
        await AssertNoNotificationAsync(guestEvents);
        await AssertNoNotificationAsync(secondGuestEvents);
        await AssertNoNotificationAsync(otherEvents);
    }

    [Fact]
    public async Task StatusChanges_NotifyStaffAndGuestsForEverySuccessfulTransition()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var session = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        var order = await SubmitOrderAsync(guest, itemId);
        var rejectedOrder = await SubmitOrderAsync(guest, itemId);
        await using var staffHub = CreateHub(staff);
        await using var guestHub = CreateHub(guest);
        var staffEvents = Observe(staffHub, nameof(IRestaurantClient.OrdersChanged));
        var guestEvents = Observe(guestHub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(staffHub);
        await ConnectAsync(guestHub);

        foreach (var status in new[] { "Accepted", "Prepared", "Served" })
        {
            await SetStatusAsync(staff, order.Id, status);
            Assert.Equal(session.SessionId, await NextAsync(staffEvents));
            Assert.Equal(session.SessionId, await NextAsync(guestEvents));
            var orders = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
            Assert.Equal(status, Assert.Single(orders, entry => entry.Id == order.Id).Status);
        }
        await SetStatusAsync(staff, rejectedOrder.Id, "Rejected", "Unavailable");
        Assert.Equal(session.SessionId, await NextAsync(staffEvents));
        Assert.Equal(session.SessionId, await NextAsync(guestEvents));
        var updated = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
        Assert.Equal("Unavailable", Assert.Single(updated, entry => entry.Id == rejectedOrder.Id).RejectionReason);
    }

    [Fact]
    public async Task SessionClosed_NotifiesAllItsGuestsAndRejectsOldTokenAfterReopening()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        using var secondGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await AuthorizeGuestAsync(secondGuest, table.AccessCode);
        var session = await GetAsync<GuestSessionSummaryDto>(guest, "/api/guest/orders/session-summary");
        var tables = await GetAsync<List<RestaurantTableDto>>(staff, "/api/Tables");
        var otherTable = tables.First(entry => entry.Id != table.TableId);
        await RestaurantTestHelper.OpenTableAsync(staff, otherTable.Id);
        using var otherGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(otherGuest, otherTable.AccessCode);

        await using var guestHub = CreateHub(guest);
        await using var secondGuestHub = CreateHub(secondGuest);
        await using var otherHub = CreateHub(otherGuest);
        var events = Observe(guestHub, nameof(IRestaurantClient.SessionClosed));
        var secondEvents = Observe(secondGuestHub, nameof(IRestaurantClient.SessionClosed));
        var otherEvents = Observe(otherHub, nameof(IRestaurantClient.SessionClosed));
        await ConnectAsync(guestHub);
        await ConnectAsync(secondGuestHub);
        await ConnectAsync(otherHub);

        using var response = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={session.SessionId}", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(session.SessionId, await NextAsync(events));
        Assert.Equal(session.SessionId, await NextAsync(secondEvents));
        await AssertNoNotificationAsync(otherEvents);

        await RestaurantTestHelper.OpenTableAsync(staff, table.TableId);
        await using var oldHub = CreateHub(guest);
        using var timeout = new CancellationTokenSource(NotificationTimeout);
        await oldHub.StartAsync(timeout.Token);
        await Assert.ThrowsAsync<HubException>(() => oldHub.InvokeAsync("SubscribeAsync", timeout.Token));

        using var newGuest = CreateAdditionalClient();
        await AuthorizeGuestAsync(newGuest, table.AccessCode);
        var newSession = await GetAsync<GuestSessionSummaryDto>(newGuest, "/api/guest/orders/session-summary");
        await using var newHub = CreateHub(newGuest);
        var newEvents = Observe(newHub, nameof(IRestaurantClient.OrdersChanged));
        var oldEvents = Observe(guestHub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(newHub);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(newGuest);
        await SubmitOrderAsync(newGuest, itemId);
        Assert.Equal(newSession.SessionId, await NextAsync(newEvents));
        await AssertNoNotificationAsync(oldEvents);
    }

    [Fact]
    public async Task LateOrderInvalidation_AfterSessionClosed_CannotRevealOrderDetails()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var order = await SubmitOrderAsync(guest, await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest));
        await SetStatusAsync(staff, order.Id, "Rejected", "Unavailable");
        var sessionId = await CurrentSessionIdAsync(staff, table.TableId);
        await using var hub = CreateHub(guest);
        var closures = Observe(hub, nameof(IRestaurantClient.SessionClosed));
        var invalidations = Observe(hub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(hub);
        using var closed = await staff.PostAsync($"/api/Tables/{table.TableId}/close?sessionId={sessionId}", null);
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);
        Assert.Equal(sessionId, await NextAsync(closures));

        // Simulate a delayed notification from a previously committed write.
        await Factory.Services.GetRequiredService<RestaurantNotifications>().OrdersChangedAsync(sessionId);
        Assert.Equal(sessionId, await NextAsync(invalidations));
        using var response = await guest.GetAsync("/api/guest/orders");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UnauthenticatedConnection_IsRejected()
    {
        using var client = await CreateClientAsync();
        await using var hub = CreateHub(client);
        using var timeout = new CancellationTokenSource(NotificationTimeout);
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => hub.StartAsync(timeout.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task FailedOrderAndStatusChange_DoNotPublishNotifications()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var itemId = await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest);
        var order = await SubmitOrderAsync(guest, itemId);
        await using var staffHub = CreateHub(staff);
        await using var guestHub = CreateHub(guest);
        var staffEvents = Observe(staffHub, nameof(IRestaurantClient.OrdersChanged));
        var guestEvents = Observe(guestHub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(staffHub);
        await ConnectAsync(guestHub);

        using var invalidOrder = await guest.PostAsJsonAsync("/api/guest/orders",
            new { items = new[] { new { menuItemId = itemId, quantity = 21 } } });
        Assert.Equal(HttpStatusCode.BadRequest, invalidOrder.StatusCode);
        using var invalidStatus = await staff.PutAsJsonAsync($"/api/staff/orders/{order.Id}/status",
            new { status = "Served" });
        Assert.Equal(HttpStatusCode.Conflict, invalidStatus.StatusCode);
        await AssertNoNotificationAsync(staffEvents);
        await AssertNoNotificationAsync(guestEvents);
    }

    private HubConnection CreateHub(HttpClient client)
    {
        var token = client.DefaultRequestHeaders.Authorization?.Parameter;
        return new HubConnectionBuilder()
            .WithUrl("https://localhost/hubs/restaurant", options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult(token);
            })
            .Build();
    }

    private static async Task ConnectAsync(HubConnection connection)
    {
        using var timeout = new CancellationTokenSource(NotificationTimeout);
        await connection.StartAsync(timeout.Token);
        await connection.InvokeAsync("SubscribeAsync", timeout.Token);
    }

    private static ChannelReader<int> Observe(HubConnection connection, string eventName)
    {
        var channel = Channel.CreateUnbounded<int>();
        connection.On<int>(eventName, sessionId => { channel.Writer.TryWrite(sessionId); });
        return channel.Reader;
    }

    private static Task<int> NextAsync(ChannelReader<int> events) => events.ReadAsync().AsTask().WaitAsync(NotificationTimeout);

    private static async Task AssertNoNotificationAsync(ChannelReader<int> events)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => events.ReadAsync(timeout.Token).AsTask());
    }

    [Fact]
    public async Task TableChanges_NotifyStaffAndMenuChanges_NotifyGuests()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        await using var staffHub = CreateHub(staff);
        await using var guestHub = CreateHub(guest);
        var tableEvents = Channel.CreateUnbounded<bool>();
        var menuEvents = Channel.CreateUnbounded<bool>();
        using var tableSubscription = staffHub.On(nameof(IRestaurantClient.TablesChanged), () => { tableEvents.Writer.TryWrite(true); });
        using var menuSubscription = guestHub.On(nameof(IRestaurantClient.MenuChanged), () => { menuEvents.Writer.TryWrite(true); });
        await ConnectAsync(staffHub);
        await ConnectAsync(guestHub);

        using var created = await staff.PostAsJsonAsync("/api/Tables", new { name = "Realtime table" });
        created.EnsureSuccessStatusCode();
        Assert.True(await tableEvents.Reader.ReadAsync().AsTask().WaitAsync(NotificationTimeout));
        var item = (await GetMenuItemsAsync(staff, staff: true))[0];
        using var changed = await staff.PatchAsJsonAsync($"/api/staff/menu/{item.Id}/availability",
            new { isAvailable = false, version = item.Version });
        changed.EnsureSuccessStatusCode();
        Assert.True(await menuEvents.Reader.ReadAsync().AsTask().WaitAsync(NotificationTimeout));
    }

    [Fact]
    public async Task RejectedOrder_NotificationInvalidatesSnapshotAndReasonIsAvailableThroughRest()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var order = await SubmitOrderAsync(guest, await RestaurantTestHelper.GetFirstMenuItemIdAsync(guest));
        var sessionId = await CurrentSessionIdAsync(staff, table.TableId);
        await using var hub = CreateHub(guest);
        var events = Observe(hub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(hub);
        await SetStatusAsync(staff, order.Id, "Rejected", "Unavailable");
        Assert.Equal(sessionId, await NextAsync(events));
        var orders = await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders");
        var rejected = Assert.Single(orders, entry => entry.Id == order.Id);
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Unavailable", rejected.RejectionReason);
        await AssertNoNotificationAsync(events);
    }

    [Fact]
    public async Task StaffLogout_RevokedTokenCannotConnectAgain()
    {
        using var staff = await CreateClientAsync();
        await AuthorizeStaffAsync(staff);
        using var otherStaff = CreateAdditionalClient();
        await AuthorizeStaffAsync(otherStaff);
        await using var revokedHub = CreateHub(staff);
        await using var otherHub = CreateHub(otherStaff);
        var disconnected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        revokedHub.Closed += _ => { disconnected.TrySetResult(true); return Task.CompletedTask; };
        await ConnectAsync(revokedHub);
        await ConnectAsync(otherHub);
        using var logout = await staff.PostAsync("/api/Auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.True(await disconnected.Task.WaitAsync(NotificationTimeout));
        Assert.Equal(HubConnectionState.Connected, otherHub.State);
        await using var retry = CreateHub(staff);
        using var timeout = new CancellationTokenSource(NotificationTimeout);
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => retry.StartAsync(timeout.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task ReconnectedGuest_CanReloadMissedChangesAndReceiveNewEvents()
    {
        using var staff = await CreateClientAsync();
        var table = await OpenFirstTableAsync(staff);
        using var guest = CreateAdditionalClient();
        await AuthorizeGuestAsync(guest, table.AccessCode);
        var item = (await GetMenuItemsAsync(guest))[0];
        await using var hub = CreateHub(guest);
        await ConnectAsync(hub);
        await hub.StopAsync();
        var order = await SubmitOrderAsync(guest, item.Id);
        await SetStatusAsync(staff, order.Id, "Accepted");

        var events = Observe(hub, nameof(IRestaurantClient.OrdersChanged));
        await ConnectAsync(hub);
        var current = Assert.Single(await GetAsync<List<OrderResponseDto>>(guest, "/api/guest/orders"));
        Assert.Equal("Accepted", current.Status);
        await SetStatusAsync(staff, order.Id, "Prepared");
        Assert.Equal(await CurrentSessionIdAsync(staff, table.TableId), await NextAsync(events));
    }
}
