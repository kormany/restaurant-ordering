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

    public event Action? GuestChanged;
    public event Action? StaffChanged;
    public event Action? StateChanged;

    public bool GuestConnected => _guestReady && _guestConnection?.State == HubConnectionState.Connected;
    public bool StaffConnected => _staffReady && _staffConnection?.State == HubConnectionState.Connected;
    public string? GuestNotice { get; private set; }
    public string? StaffNotice { get; private set; }
    public bool GuestSessionEnded { get; private set; }
    public bool StaffSessionEnded { get; private set; }
    public IReadOnlyList<OrderResponseDto> GuestOrders => session.Guest is { } guest && _guestOrdersToken == guest.Token ? _guestOrders : [];
    public bool GuestOrdersCurrent => session.Guest is { } guest && _guestOrdersToken == guest.Token && !_guestOrdersPending && !_guestOrdersLoading && GuestConnected;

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
            GuestChanged?.Invoke();
        }
        if (expired.StaffExpired)
        {
            StaffSessionEnded = true;
            StaffNotice = "A személyzeti bejelentkezés lejárt. Jelentkezz be újra.";
            StaffChanged?.Invoke();
        }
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
            _guestOrders = [];
            _guestOrdersToken = null;
            _guestOrdersPending = guest is not null;
            await DisconnectGuestAsync();
            _guestToken = guest?.Token;
            if (guest is not null || !GuestSessionEnded)
                GuestNotice = null;
            if (guest is not null)
                GuestSessionEnded = false;
            if (ended) GuestChanged?.Invoke();
        }
        if (guest is null) return;
        if (GuestConnected)
        {
            if (_guestOrdersPending) await RefreshGuestOrdersAsync(guest.Token);
            return;
        }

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
                if (session.Guest?.Token == guest.Token && sessionId == guest.SessionId)
                {
                    GuestSessionEnded = false;
                    GuestNotice ??= "Az asztal rendelései frissültek.";
                    _guestOrdersPending = true;
                    _ = RefreshGuestOrdersAsync(guest.Token);
                    GuestChanged?.Invoke();
                    StateChanged?.Invoke();
                }
            });
            connection.On<int, int, string, string?>(nameof(IRestaurantClient.OrderStatusChanged), (sessionId, orderId, status, reason) =>
            {
                if (session.Guest?.Token != guest.Token || sessionId != guest.SessionId) return;
                GuestNotice = $"#{orderId} rendelés: {OrderStatusDisplay.Label(status)}.";
                if (!string.IsNullOrWhiteSpace(reason)) GuestNotice += $" Indok: {reason}";
                _guestOrdersPending = true;
                GuestChanged?.Invoke();
                StateChanged?.Invoke();
            });
            connection.On(nameof(IRestaurantClient.MenuChanged), () =>
            {
                if (session.Guest?.Token == guest.Token) GuestChanged?.Invoke();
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
                GuestChanged?.Invoke();
                await RefreshGuestOrdersAsync(guest.Token);
            }
        }
        catch (HttpRequestException exception)
        {
            if (session.Guest is null)
            {
                GuestSessionEnded = true;
                GuestNotice = "Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.";
                GuestChanged?.Invoke();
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
                StaffChanged?.Invoke();
            }
        }
        if (staff is null || StaffConnected)
            return;

        await DisconnectStaffAsync();
        try
        {
            var connection = CreateConnection(staff.Token);
            _staffConnection = connection;
            connection.On<int>(nameof(IRestaurantClient.OrdersChanged), _ => NotifyStaff(staff.Token, "A rendeléslista frissült."));
            connection.On(nameof(IRestaurantClient.TablesChanged), () => NotifyStaff(staff.Token, "Az asztallista frissült."));
            connection.On(nameof(IRestaurantClient.MenuChanged), () => NotifyStaff(staff.Token, "Az étlap frissült."));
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
                StaffChanged?.Invoke();
            }
        }
        catch (HttpRequestException exception) when (exception.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            if (session.Staff?.Token == staff.Token)
            {
                session.Logout();
                StaffSessionEnded = true;
                StaffNotice = "A személyzeti bejelentkezés már nem érvényes. Jelentkezz be újra.";
                StaffChanged?.Invoke();
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(exception, "Staff SignalR connection is unavailable.");
        }
    }

    private async Task RefreshGuestOrdersAsync(string token)
    {
        if (_guestOrdersLoading || session.Guest?.Token != token) return;
        _guestOrdersLoading = true;
        _guestOrdersPending = false;
        try
        {
            var orders = await guestApi.GetOrdersAsync();
            if (session.Guest?.Token == token)
            {
                _guestOrders = orders;
                _guestOrdersToken = token;
            }
        }
        catch (Exception exception)
        {
            if (session.Guest?.Token == token) _guestOrdersPending = true;
            else if (session.Guest is null)
            {
                GuestSessionEnded = true;
                GuestNotice = "Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.";
                GuestChanged?.Invoke();
            }
            logger.LogDebug(exception, "Guest order snapshot could not be refreshed.");
        }
        finally
        {
            _guestOrdersLoading = false;
            StateChanged?.Invoke();
        }
    }

    private void NotifyStaff(string token, string notice)
    {
        if (session.Staff?.Token == token)
        {
            StaffNotice = notice;
            StaffChanged?.Invoke();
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
        GuestChanged?.Invoke();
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
