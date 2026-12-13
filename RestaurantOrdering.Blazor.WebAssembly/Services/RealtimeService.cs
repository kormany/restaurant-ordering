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

    public event Action? GuestChanged;
    public event Action? StaffChanged;
    public event Action? StateChanged;

    public bool GuestConnected => _guestReady && _guestConnection?.State == HubConnectionState.Connected;
    public bool StaffConnected => _staffReady && _staffConnection?.State == HubConnectionState.Connected;
    public string? GuestNotice { get; private set; }
    public string? StaffNotice { get; private set; }
    public bool GuestSessionEnded { get; private set; }

    // Only the connection state is checked periodically; data is refreshed on notifications or reconnection.
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            await Task.WhenAll(SyncGuestAsync(cancellationToken), SyncStaffAsync(cancellationToken));
            StateChanged?.Invoke();
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private async Task SyncGuestAsync(CancellationToken cancellationToken)
    {
        var guest = session.Guest;
        if (_guestToken != guest?.Token)
        {
            await DisconnectGuestAsync();
            _guestToken = guest?.Token;
            if (guest is not null || !GuestSessionEnded)
                GuestNotice = null;
            if (guest is not null)
                GuestSessionEnded = false;
        }
        if (guest is null || GuestConnected)
            return;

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
                    GuestNotice = "Az asztal rendelései frissültek.";
                    GuestChanged?.Invoke();
                    StateChanged?.Invoke();
                }
            });
            connection.On<int>(nameof(IRestaurantClient.SessionClosed), sessionId =>
            {
                if (session.Guest?.Token == guest.Token && sessionId == guest.SessionId)
                    EndGuestSession();
            });
            connection.Closed += _ =>
            {
                _guestReady = false;
                StateChanged?.Invoke();
                return Task.CompletedTask;
            };
            await StartAndSubscribeAsync(connection, cancellationToken);
            if (session.Guest?.Token == guest.Token)
            {
                _guestReady = true;
                GuestChanged?.Invoke();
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
            StaffNotice = null;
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
            connection.Closed += _ =>
            {
                _staffReady = false;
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
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(exception, "Staff SignalR connection is unavailable.");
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
            await connection.DisposeAsync();
        }
    }

    private async Task DisconnectStaffAsync()
    {
        _staffReady = false;
        if (_staffConnection is { } connection)
        {
            _staffConnection = null;
            await connection.DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectGuestAsync();
        await DisconnectStaffAsync();
    }
}
