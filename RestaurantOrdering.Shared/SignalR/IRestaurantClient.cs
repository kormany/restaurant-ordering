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
    /// A specific order status changed in the authorized guest session
    /// </summary>
    Task OrderStatusChanged(int sessionId, int orderId, string status, string? rejectionReason);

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
}
