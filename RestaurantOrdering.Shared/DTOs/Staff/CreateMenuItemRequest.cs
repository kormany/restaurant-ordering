using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// New menu item details
/// </summary>
public class CreateMenuItemRequest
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
}
