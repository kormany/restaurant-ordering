using System;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Successful staff authentication result
/// </summary>
public class StaffLoginResponse
{
    /// <summary>
    /// JWT bearer access token
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Token expiration time in UTC
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Staff member's email address
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Staff member's full name
    /// </summary>
    public string FullName { get; set; } = string.Empty;
}
