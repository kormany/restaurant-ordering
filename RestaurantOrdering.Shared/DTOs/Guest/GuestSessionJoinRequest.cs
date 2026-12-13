namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>
/// Session join request
/// </summary>
public class GuestSessionJoinRequest
{
    /// <summary>
    /// Permanent unique table access code
    /// </summary>
    public string AccessCode { get; set; } = string.Empty;
}
