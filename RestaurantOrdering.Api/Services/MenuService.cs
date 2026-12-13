using RestaurantOrdering.Api.Hubs;

using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.DataAccess.Models;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Menu management service
/// </summary>
public class MenuService : IMenuService
{
    private readonly ApplicationDbContext _context;
    private readonly RestaurantNotifications _notifications;

    /// <summary>
    /// Constructor
    /// </summary>
    public MenuService(ApplicationDbContext context, RestaurantNotifications notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    /// <inheritdoc />
    public async Task<List<MenuCategoryDto>> GetMenuAsync(bool includeUnavailable = false)
    {
        return await _context.MenuCategories
            .AsNoTracking()
            .OrderBy(category => category.DisplayOrder)
            .Select(category => new MenuCategoryDto
            {
                Id = category.Id,
                Name = category.Name,
                DisplayOrder = category.DisplayOrder,

                Items = category.MenuItems
                    .Where(item => !item.IsDeleted && (includeUnavailable || item.IsAvailable))
                    .OrderBy(item => item.Name)
                    .Select(item => new MenuItemDto
                    {
                        Id = item.Id,
                        Name = item.Name,
                        Description = item.Description,
                        Price = item.Price,
                        Version = item.Version,
                        Allergens = item.Allergens,
                        Tags = item.Tags,
                        IsAvailable = item.IsAvailable
                    })
                    .ToList()
            })
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<MenuItemDto> CreateMenuItemAsync(
        CreateMenuItemRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var categoryExists = await _context.MenuCategories
            .AnyAsync(category => category.Id == request.MenuCategoryId);

        if (!categoryExists)
        {
            throw new KeyNotFoundException(
                "Menu category not found.");
        }

        var item = new MenuItem
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Price = request.Price,
            MenuCategoryId = request.MenuCategoryId,
            Allergens = request.Allergens,
            Tags = request.Tags,
            IsAvailable = true,
            IsDeleted = false
        };

        _context.MenuItems.Add(item);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.MenuChangedAsync();

        return MapToDto(item);
    }

    /// <inheritdoc />
    public async Task<MenuItemDto> UpdateMenuItemAsync(
        int id,
        UpdateMenuItemRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var item = await _context.MenuItems
            .FirstOrDefaultAsync(item =>
                item.Id == id && !item.IsDeleted);

        if (item == null)
        {
            throw new KeyNotFoundException(
                "Menu item to update not found.");
        }

        var categoryExists = await _context.MenuCategories
            .AnyAsync(category =>
                category.Id == request.MenuCategoryId);

        if (!categoryExists)
        {
            throw new KeyNotFoundException(
                "Menu category not found.");
        }

        CheckVersion(item, request.Version);
        item.Version++;
        item.Name = request.Name.Trim();
        item.Description = request.Description?.Trim() ?? string.Empty;
        item.Price = request.Price;
        item.MenuCategoryId = request.MenuCategoryId;
        item.IsAvailable = request.IsAvailable;
        item.Allergens = request.Allergens;
        item.Tags = request.Tags;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.MenuChangedAsync();

        return MapToDto(item);
    }

    /// <inheritdoc />
    public async Task DeleteMenuItemAsync(int id, int version)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var item = await _context.MenuItems
            .FirstOrDefaultAsync(item =>
                item.Id == id && !item.IsDeleted);

        if (item == null)
        {
            throw new KeyNotFoundException(
                "Menu item to remove not found.");
        }

        CheckVersion(item, version);
        item.Version++;
        item.IsDeleted = true;
        item.IsAvailable = false;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.MenuChangedAsync();
    }

    /// <inheritdoc />
    public async Task<MenuItemDto> UpdateMenuItemAvailabilityAsync(
        int id,
        UpdateMenuItemAvailabilityRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var item = await _context.MenuItems
            .FirstOrDefaultAsync(item =>
                item.Id == id && !item.IsDeleted);

        if (item == null)
        {
            throw new KeyNotFoundException(
                "Menu item not found.");
        }

        CheckVersion(item, request.Version);
        item.Version++;
        item.IsAvailable = request.IsAvailable;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.MenuChangedAsync();

        return MapToDto(item);
    }

    private static void CheckVersion(MenuItem item, int version)
    {
        if (item.Version != version)
            throw new InvalidOperationException("The menu item has changed. Reload it before editing.");
    }

    private static MenuItemDto MapToDto(MenuItem item)
    {
        return new MenuItemDto
        {
            Id = item.Id,
            Name = item.Name,
            Description = item.Description,
            Price = item.Price,
            Version = item.Version,
            Allergens = item.Allergens,
            Tags = item.Tags,
            IsAvailable = item.IsAvailable
        };
    }
}
