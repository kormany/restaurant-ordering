namespace RestaurantOrdering.Shared.SignalR;

/// <summary>
/// Real-time notifications sent to authorized restaurant clients
/// </summary>
public interface IRestaurantClient
{
    /// <summary>
    /// Orders in the specified session have changed
    /// </summary>
    Task OrdersChanged(int sessionId);

    /// <summary>
    /// The public menu has changed
    /// </summary>
    Task MenuChanged();

    /// <summary>
    /// The specified session has been closed
    /// </summary>
    Task SessionClosed(int sessionId);

    /// <summary>
    /// The staff table list has changed
    /// </summary>
    Task TablesChanged();

    /// <summary>
    /// Waiter call state has changed for the specified session.
    /// </summary>
    Task WaiterCallsChanged(int sessionId);
}
