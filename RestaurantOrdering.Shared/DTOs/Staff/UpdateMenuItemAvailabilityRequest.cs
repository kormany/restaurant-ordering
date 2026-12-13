using System.Text.Json.Serialization;
namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// New availability status of the menu item
/// </summary>
public class UpdateMenuItemAvailabilityRequest
{
    /// <summary>
    /// Whether the menu item is currently available to order
    /// </summary>
    [JsonRequired]
    public bool IsAvailable { get; set; }
}
