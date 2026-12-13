using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Updated menu item details
/// </summary>
public class UpdateMenuItemRequest
{
    /// <summary>
    /// Display name
    /// </summary>
    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Menu item description
    /// </summary>
    [StringLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// Unit price in HUF as a positive integer
    /// </summary>
    [Range(1, int.MaxValue)]
    public int Price { get; set; }

    /// <summary>
    /// ID of the selected menu category
    /// </summary>
    [Range(1, int.MaxValue)]
    public int MenuCategoryId { get; set; }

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
