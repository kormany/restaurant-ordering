using System.Collections.Generic;

namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>
/// New order details, excluding prices
/// </summary>
public class CreateOrderRequest
{
    /// <summary>
    /// Optional unique request ID. Reuse it to safely retry the same order within the session.
    /// </summary>
    public Guid? RequestId { get; set; }

    /// <summary>
    /// List of items to order, containing at least one item
    /// </summary>
    public List<CreateOrderItemRequest?>? Items { get; set; } = new();
}

/// <summary>
/// Item to order
/// </summary>
public class CreateOrderItemRequest
{
    /// <summary>
    /// Menu item ID
    /// </summary>
    public int MenuItemId { get; set; }

    /// <summary>
    /// Number of portions ordered (1–20)
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Optional note, up to 500 characters
    /// </summary>
    public string? Note { get; set; }
}
