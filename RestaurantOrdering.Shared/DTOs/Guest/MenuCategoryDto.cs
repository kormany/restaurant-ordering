using System.Collections.Generic;

namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>
/// Menu category with its items
/// </summary>
public class MenuCategoryDto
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
    /// Display order of the category
    /// </summary>
    public int DisplayOrder { get; set; }

    /// <summary>
    /// List of associated items
    /// </summary>
    public List<MenuItemDto> Items { get; set; } = new();
}

/// <summary>
/// Menu item
/// </summary>
public class MenuItemDto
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
    /// Menu item description
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Unit price in HUF as a positive integer
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Version used to detect stale staff edits
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Allergen bit mask: gluten, crustaceans, eggs, fish, peanuts, soy, milk, nuts, celery, mustard, sesame, sulphites, lupin, molluscs (bits 0-13).
    /// </summary>
    public int Allergens { get; set; }

    /// <summary>
    /// Tag bit mask: vegetarian, vegan, spicy (bits 0-2).
    /// </summary>
    public int Tags { get; set; }

    /// <summary>
    /// Whether the menu item is currently available to order
    /// </summary>
    public bool IsAvailable { get; set; }
}
