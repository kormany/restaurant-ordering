using System;

namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>
/// Current session summary
/// </summary>
public class GuestSessionSummaryDto
{
    /// <summary>
    /// Session ID
    /// </summary>
    public int SessionId { get; set; }

    /// <summary>
    /// Table name
    /// </summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// Session opening time in UTC
    /// </summary>
    public DateTime OpenedAt { get; set; }

    /// <summary>
    /// Number of non-rejected orders
    /// </summary>
    public int OrderCount { get; set; }

    /// <summary>
    /// Server-calculated total in HUF
    /// </summary>
    public decimal TotalAmount { get; set; }
}
