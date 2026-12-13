
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Menu management service
/// </summary>
public interface IMenuService
{
    /// <summary>
    /// Get the menu, optionally including unavailable items
    /// </summary>
    Task<List<MenuCategoryDto>> GetMenuAsync(bool includeUnavailable = false);

    /// <summary>
    /// Create a new menu item
    /// </summary>
    Task<MenuItemDto> CreateMenuItemAsync(
        CreateMenuItemRequest request);

    /// <summary>
    /// Update a menu item
    /// </summary>
    Task<MenuItemDto> UpdateMenuItemAsync(
        int id,
        UpdateMenuItemRequest request);

    /// <summary>
    /// Soft-delete a menu item
    /// </summary>
    Task DeleteMenuItemAsync(int id, int version);

    /// <summary>
    /// Update menu item availability
    /// </summary>
    Task<MenuItemDto> UpdateMenuItemAvailabilityAsync(
        int id,
        UpdateMenuItemAvailabilityRequest request);
}