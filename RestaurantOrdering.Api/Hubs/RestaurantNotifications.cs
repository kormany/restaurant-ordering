using Microsoft.AspNetCore.SignalR;
using RestaurantOrdering.Shared.SignalR;

namespace RestaurantOrdering.Api.Hubs;

/// <summary>
/// Publishes notifications after successful database commits
/// </summary>
public class RestaurantNotifications
{
    private readonly IHubContext<RestaurantHub, IRestaurantClient> _hub;
    private readonly ILogger<RestaurantNotifications> _logger;

    /// <summary>
    /// Constructor
    /// </summary>
    public RestaurantNotifications(IHubContext<RestaurantHub, IRestaurantClient> hub,
        ILogger<RestaurantNotifications> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    /// <summary>
    /// Notify staff and the affected session of an order change
    /// </summary>
    public Task OrdersChangedAsync(int sessionId) => PublishAsync(() => Task.WhenAll(
        _hub.Clients.Group(RestaurantHub.StaffGroup).OrdersChanged(sessionId),
        _hub.Clients.Group(RestaurantHub.SessionGroup(sessionId)).OrdersChanged(sessionId)));

    /// <summary>
    /// Notify guests of session closure and refresh the staff table list
    /// </summary>
    public Task SessionClosedAsync(int sessionId) => PublishAsync(() => Task.WhenAll(
        _hub.Clients.Group(RestaurantHub.SessionGroup(sessionId)).SessionClosed(sessionId),
        _hub.Clients.Group(RestaurantHub.StaffGroup).TablesChanged()));

    /// <summary>
    /// Notify staff of table changes
    /// </summary>
    public Task TablesChangedAsync() => PublishAsync(() =>
        _hub.Clients.Group(RestaurantHub.StaffGroup).TablesChanged());

    /// <summary>
    /// Notify connected clients of a public menu change
    /// </summary>
    public Task MenuChangedAsync() => PublishAsync(() => _hub.Clients.All.MenuChanged());

    /// <summary>Notify staff and the affected guests of a waiter call change.</summary>
    public Task WaiterCallsChangedAsync(int sessionId) => PublishAsync(() => Task.WhenAll(
        _hub.Clients.Group(RestaurantHub.StaffGroup).WaiterCallsChanged(sessionId),
        _hub.Clients.Group(RestaurantHub.SessionGroup(sessionId)).WaiterCallsChanged(sessionId)));

    private async Task PublishAsync(Func<Task> publish)
    {
        try
        {
            await publish();
        }
        catch (Exception exception)
        {
            // A notification failure must not turn a committed write into a failed REST response.
            _logger.LogError(exception, "Could not publish restaurant notification.");
        }
    }
}
