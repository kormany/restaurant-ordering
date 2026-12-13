namespace RestaurantOrdering.Shared.Enums;

/// <summary>
/// Lifecycle status of an order
/// </summary>
public enum OrderStatus
{
    /// <summary>
    /// The order has been submitted by a guest
    /// </summary>
    Submitted,

    /// <summary>
    /// The order has been accepted by staff
    /// </summary>
    Accepted,

    /// <summary>
    /// The order is ready to be served
    /// </summary>
    Prepared,

    /// <summary>
    /// The order has been served
    /// </summary>
    Served,

    /// <summary>
    /// The order has been rejected by staff
    /// </summary>
    Rejected
}
