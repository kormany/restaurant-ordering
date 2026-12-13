namespace RestaurantOrdering.Shared.DTOs;

/// <summary>
/// API error or operation result message
/// </summary>
public class ErrorResponse
{
    /// <summary>
    /// User-facing message
    /// </summary>
    public string Message { get; set; } = string.Empty;
}
