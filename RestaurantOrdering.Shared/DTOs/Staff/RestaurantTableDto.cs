using System;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Table and current session details
/// </summary>
public class RestaurantTableDto
{
    /// <summary>
    /// Unique resource identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Display name
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Permanent unique table access code
    /// </summary>
    public string AccessCode { get; set; } = string.Empty;

    /// <summary>
    /// Whether the table has an open session
    /// </summary>
    public bool IsOpen { get; set; }

    /// <summary>
    /// ID of the current open session, or null when closed
    /// </summary>
    public int? CurrentSessionId { get; set; }

    /// <summary>
    /// Opening time in UTC, or null if the table is closed
    /// </summary>
    public DateTime? OpenedAt { get; set; }

    /// <summary>
    /// Total in HUF of non-rejected orders in the current session
    /// </summary>
    public decimal CurrentSessionTotal { get; set; }
}
