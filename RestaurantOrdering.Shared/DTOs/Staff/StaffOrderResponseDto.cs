
using System;
using System.Collections.Generic;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Order details for staff
/// </summary>
public class StaffOrderResponseDto
{
    /// <summary>
    /// Unique resource identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Session ID
    /// </summary>
    public int SessionId { get; set; }

    /// <summary>
    /// Whether the table session is still open
    /// </summary>
    public bool IsSessionOpen { get; set; }

    /// <summary>
    /// Table name
    /// </summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// Order submission time in UTC
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Server-calculated total in HUF
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Order status: Submitted, Accepted, Prepared, Served or Rejected
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Rejection reason, required when rejecting an order
    /// </summary>
    public string? RejectionReason { get; set; }

    /// <summary>
    /// List of associated items
    /// </summary>
    public List<StaffOrderItemDto> Items { get; set; } = new();
}

/// <summary>
/// Order item details for staff
/// </summary>
public class StaffOrderItemDto
{
    /// <summary>
    /// Menu item ID
    /// </summary>
    public int MenuItemId { get; set; }

    /// <summary>
    /// Menu item name at the time of ordering
    /// </summary>
    public string ItemName { get; set; } = string.Empty;

    /// <summary>
    /// Unit price in HUF at the time of ordering
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Number of portions ordered (1–20)
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Unit price multiplied by quantity, in HUF
    /// </summary>
    public decimal Subtotal { get; set; }

    /// <summary>
    /// Optional note, up to 500 characters
    /// </summary>
    public string? Note { get; set; }
}
