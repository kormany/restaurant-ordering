using System;

namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>
/// Session join result and guest token
/// </summary>
public class GuestSessionJoinResponse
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
    /// Time of joining the session in UTC
    /// </summary>
    public DateTime JoinedAt { get; set; }

    /// <summary>
    /// Token expiration time in UTC
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// JWT bearer access token
    /// </summary>
    public string Token { get; set; } = string.Empty;
}
