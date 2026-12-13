using System;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Session of the opened table
/// </summary>
public class TableSessionResponse
{
    /// <summary>
    /// Session ID
    /// </summary>
    public int SessionId { get; set; }

    /// <summary>
    /// Table ID
    /// </summary>
    public int RestaurantTableId { get; set; }

    /// <summary>
    /// Table name
    /// </summary>
    public string TableName { get; set; } = string.Empty;

    /// <summary>
    /// Opening time in UTC, or null if the table is closed
    /// </summary>
    public DateTime OpenedAt { get; set; }

    /// <summary>
    /// Permanent unique table access code
    /// </summary>
    public string AccessCode { get; set; } = string.Empty;
}
