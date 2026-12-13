using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// New availability status of the menu item
/// </summary>
public class UpdateMenuItemAvailabilityRequest
{
    /// <summary>
    /// Version of the item when it was read
    /// </summary>
    [JsonRequired]
    [Range(0, int.MaxValue)]
    public int Version { get; set; }

    /// <summary>
    /// Whether the menu item is currently available to order
    /// </summary>
    [JsonRequired]
    public bool IsAvailable { get; set; }
}
