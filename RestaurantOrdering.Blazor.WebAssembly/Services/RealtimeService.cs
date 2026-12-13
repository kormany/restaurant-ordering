using RestaurantOrdering.Shared.DTOs.Guest;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantOrdering.Shared.SignalR;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public sealed class RealtimeService(HttpClient httpClient, SessionState session, GuestService guestApi,
    ILogger<RealtimeService> logger) : IAsyncDisposable
{
    private HubConnection? _guestConnection;
    private HubConnection? _staffConnection;
    private string? _guestToken;
    private string? _staffToken;
    private bool _guestReady;
    private bool _staffReady;
    private bool _guestOrdersPending;
    private bool _guestOrdersLoading;
    private string? _guestOrdersToken;
    private List<OrderResponseDto> _guestOrders = [];

    private DateTime _nextSafetyRefresh = DateTime.UtcNow.AddSeconds(30);

    public event Action<RealtimeChange>? GuestChanged;
    public event Action<RealtimeChange>? StaffChanged;
    public event Action? StateChanged;

    public bool GuestConnected => _guestReady && _guestConnection?.State == HubConnectionState.Connected;
    public bool StaffConnected => _staffReady && _staffConnection?.State == HubConnectionState.Connected;
    private string? _guestNotice;
    private string? _guestNoticeToken;
    public string? GuestNotice
    {
        get => session.Guest?.Token == _guestNoticeToken ? _guestNotice : null;
        private set
        {
            _guestNotice = value;
            _guestNoticeToken = session.Guest?.Token;
        }
    }
    public string? StaffNotice { get; private set; }
    public bool GuestSessionEnded { get; private set; }
    public bool StaffSessionEnded { get; private set; }
    public IReadOnlyList<OrderResponseDto> GuestOrders => session.Guest is { } guest && _guestOrdersToken == guest.Token ? _guestOrders : [];
    public bool GuestOrdersAvailable => session.Guest is { } guest && _guestOrdersToken == guest.Token;
    public bool GuestOrdersCurrent => GuestOrdersAvailable && !_guestOrdersPending && !_guestOrdersLoading && GuestConnected;

    // Independent loops keep one slow connection from blocking the other or the UI retry timer.
    public Task RunAsync(CancellationToken cancellationToken) => Task.WhenAll(
        RunLoopAsync(SyncGuestAsync, cancellationToken),
        RunLoopAsync(SyncStaffAsync, cancellationToken),
        RunLoopAsync(TickAsync, cancellationToken));

    private Task TickAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expired = session.ExpireSessions();
        if (expired.GuestExpired)
        {
            GuestSessionEnded = true;
            GuestNotice = "A vendégmunkamenet lejárt. Csatlakozz újra az asztalhoz.";
            GuestChanged?.Invoke(RealtimeChange.Session);
        }
        if (expired.StaffExpired)
        {
            StaffSessionEnded = true;
            StaffNotice = "A személyzeti bejelentkezés lejárt. Jelentkezz be újra.";
            StaffChanged?.Invoke(RealtimeChange.All);
        }
        if (DateTime.UtcNow >= _nextSafetyRefresh)
        {
            _nextSafetyRefresh = DateTime.UtcNow.AddSeconds(30);
            if (session.Guest is not null)
            {
                _guestOrdersPending = true;
                GuestChanged?.Invoke(RealtimeChange.Menu);
            }
            if (session.Staff is not null) StaffChanged?.Invoke(RealtimeChange.All);
        }
        if (session.Guest is { } guest && (_guestOrdersPending || _guestOrdersToken != guest.Token))
            _ = RefreshGuestOrdersAsync(guest.Token);
        StateChanged?.Invoke();
        return Task.CompletedTask;
    }

    private async Task RunLoopAsync(Func<CancellationToken, Task> sync, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            try { await sync(cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return; }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "SignalR synchronization failed; it will be retried.");
            }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private async Task SyncGuestAsync(CancellationToken cancellationToken)
    {
        var guest = session.Guest;
        if (_guestToken != guest?.Token)
        {
            var ended = _guestToken is not null && guest is null;
            if (_guestOrdersToken != guest?.Token)
            {
                _guestOrders = [];
                _guestOrdersToken = null;
                _guestOrdersPending = guest is not null;
            }
            await DisconnectGuestAsync();
            _guestToken = guest?.Token;
            if (guest is not null || !GuestSessionEnded)
                GuestNotice = null;
            if (guest is not null)
                GuestSessionEnded = false;
            if (ended) GuestChanged?.Invoke(RealtimeChange.Session);
        }
        if (guest is null) return;
        if (GuestConnected) return;

        await DisconnectGuestAsync();
        try
        {
            // Detect closure that occurred while the connection was unavailable.
            await guestApi.GetSessionSummaryAsync();
            if (session.Guest?.Token != guest.Token)
                return;

            var connection = CreateConnection(guest.Token);
            _guestConnection = connection;
            connection.On<int>(nameof(IRestaurantClient.OrdersChanged), sessionId =>
            {
                if (session.Guest?.Token != guest.Token || sessionId != guest.SessionId) return;
                _guestOrdersPending = true;
                GuestNotice = null;
                _ = RefreshGuestOrdersAsync(guest.Token);
                StateChanged?.Invoke();
            });
            connection.On<int>(nameof(IRestaurantClient.WaiterCallsChanged), sessionId =>
            {
                if (session.Guest?.Token == guest.Token && sessionId == guest.SessionId) GuestChanged?.Invoke(RealtimeChange.WaiterCalls);
            });
            connection.On(nameof(IRestaurantClient.MenuChanged), () =>
            {
                if (session.Guest?.Token == guest.Token) GuestChanged?.Invoke(RealtimeChange.Menu);
            });
            connection.On<int>(nameof(IRestaurantClient.SessionClosed), sessionId =>
            {
                if (session.Guest?.Token == guest.Token && sessionId == guest.SessionId)
                    EndGuestSession();
            });
            connection.Closed += _ =>
            {
                if (ReferenceEquals(_guestConnection, connection)) _guestReady = false;
                StateChanged?.Invoke();
                return Task.CompletedTask;
            };
            await StartAndSubscribeAsync(connection, cancellationToken);
            if (session.Guest?.Token == guest.Token)
            {
                _guestReady = true;
                _guestOrdersPending = true;
                GuestChanged?.Invoke(RealtimeChange.Menu);
                await RefreshGuestOrdersAsync(guest.Token);
            }
        }
        catch (HttpRequestException exception)
        {
            if (session.Guest is null)
            {
                GuestSessionEnded = true;
                GuestNotice = "Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.";
                GuestChanged?.Invoke(RealtimeChange.Session);
            }
            logger.LogDebug(exception, "Guest session could not be refreshed.");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(exception, "Guest SignalR connection is unavailable.");
        }
    }

    private async Task SyncStaffAsync(CancellationToken cancellationToken)
    {
        var staff = session.Staff;
        if (_staffToken != staff?.Token)
        {
            await DisconnectStaffAsync();
            _staffToken = staff?.Token;
            if (staff is not null)
            {
                StaffSessionEnded = false;
                StaffNotice = null;
            }
            else
            {
                if (!StaffSessionEnded) StaffNotice = null;
                StaffChanged?.Invoke(RealtimeChange.All);
            }
        }
        if (staff is null || StaffConnected)
            return;

        await DisconnectStaffAsync();
        try
        {
            var connection = CreateConnection(staff.Token);
            _staffConnection = connection;
            connection.On<int>(nameof(IRestaurantClient.OrdersChanged), _ => NotifyStaff(staff.Token, RealtimeChange.Orders));
            connection.On<int>(nameof(IRestaurantClient.WaiterCallsChanged), _ => NotifyStaff(staff.Token, RealtimeChange.WaiterCalls));
            connection.On(nameof(IRestaurantClient.TablesChanged), () => NotifyStaff(staff.Token, RealtimeChange.Tables));
            connection.On(nameof(IRestaurantClient.MenuChanged), () => NotifyStaff(staff.Token, RealtimeChange.Menu));
            connection.Closed += _ =>
            {
                if (ReferenceEquals(_staffConnection, connection)) _staffReady = false;
                StateChanged?.Invoke();
                return Task.CompletedTask;
            };
            await StartAndSubscribeAsync(connection, cancellationToken);
            if (session.Staff?.Token == staff.Token)
            {
                _staffReady = true;
                StaffChanged?.Invoke(RealtimeChange.All);
            }
        }
        catch (HttpRequestException exception) when (exception.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            if (session.Staff?.Token == staff.Token)
            {
                session.Logout();
                StaffSessionEnded = true;
                StaffNotice = "A személyzeti bejelentkezés már nem érvényes. Jelentkezz be újra.";
                StaffChanged?.Invoke(RealtimeChange.All);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(exception, "Staff SignalR connection is unavailable.");
        }
    }

    public Task RequestGuestOrdersAsync()
    {
        if (session.Guest is not { } guest) return Task.CompletedTask;
        _guestOrdersPending = true;
        return RefreshGuestOrdersAsync(guest.Token);
    }

    private async Task RefreshGuestOrdersAsync(string token)
    {
        if (_guestOrdersLoading || session.Guest?.Token != token) return;
        _guestOrdersLoading = true;
        _guestOrdersPending = false;
        StateChanged?.Invoke();
        try
        {
            var orders = await guestApi.GetOrdersAsync();
            if (session.Guest?.Token == token)
            {
                // Derive notices from the authorized REST snapshot, never from event payloads.
                if (_guestOrdersToken == token && !_guestOrdersPending)
                {
                    var changed = orders.LastOrDefault(order => _guestOrders.Any(previous =>
                        previous.Id == order.Id && previous.Status != order.Status));
                    if (changed is not null)
                    {
                        GuestNotice = $"#{changed.Id} rendelés: {OrderStatusDisplay.Label(changed.Status)}.";
                        if (!string.IsNullOrWhiteSpace(changed.RejectionReason))
                            GuestNotice += $" Indok: {changed.RejectionReason}";
                    }
                    else if (orders.Any(order => !_guestOrders.Any(previous => previous.Id == order.Id)))
                        GuestNotice = "Új rendelés érkezett az asztalhoz.";
                }
                _guestOrders = orders;
                _guestOrdersToken = token;
            }
        }
        catch (Exception exception)
        {
            if (session.Guest?.Token == token) _guestOrdersPending = true;
            else if (session.Guest is null && !GuestSessionEnded)
            {
                GuestSessionEnded = true;
                GuestNotice = "Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.";
                GuestChanged?.Invoke(RealtimeChange.Session);
            }
            logger.LogDebug(exception, "Guest order snapshot could not be refreshed.");
        }
        finally
        {
            _guestOrdersLoading = false;
            GuestChanged?.Invoke(RealtimeChange.Orders);
            StateChanged?.Invoke();
        }
    }

    private void NotifyStaff(string token, RealtimeChange change)
    {
        if (session.Staff?.Token == token)
        {
            StaffNotice = change switch
            {
                RealtimeChange.Orders => "A rendeléslista frissült.",
                RealtimeChange.Tables => "Az asztallista frissült.",
                RealtimeChange.WaiterCalls => "A pincérhívások frissültek.",
                _ => "Az étlap frissült."
            };
            StaffChanged?.Invoke(change);
            StateChanged?.Invoke();
        }
    }

    private void EndGuestSession()
    {
        session.LeaveTable();
        _guestOrders = [];
        _guestOrdersToken = null;
        _guestOrdersPending = false;
        GuestSessionEnded = true;
        GuestNotice = "Az asztalt lezárták. A munkamenet véget ért.";
        GuestChanged?.Invoke(RealtimeChange.Session);
        StateChanged?.Invoke();
    }

    private HubConnection CreateConnection(string token) => new HubConnectionBuilder()
        .WithUrl(new Uri(httpClient.BaseAddress!, "hubs/restaurant"), options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(token);
        })
        .Build();

    private static async Task StartAndSubscribeAsync(HubConnection connection, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await connection.StartAsync(timeout.Token);
        await connection.InvokeAsync("SubscribeAsync", timeout.Token);
    }

    private async Task DisconnectGuestAsync()
    {
        _guestReady = false;
        if (_guestConnection is { } connection)
        {
            _guestConnection = null;
            try { await connection.DisposeAsync(); }
            catch (Exception exception) { logger.LogWarning(exception, "Could not dispose a SignalR connection."); }
        }
    }

    private async Task DisconnectStaffAsync()
    {
        _staffReady = false;
        if (_staffConnection is { } connection)
        {
            _staffConnection = null;
            try { await connection.DisposeAsync(); }
            catch (Exception exception) { logger.LogWarning(exception, "Could not dispose a SignalR connection."); }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectGuestAsync();
        await DisconnectStaffAsync();
    }
}
