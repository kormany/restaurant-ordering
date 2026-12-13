using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using RestaurantOrdering.Shared.DTOs;
using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Api.Services;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Staff menu management endpoints
/// </summary>
[ApiController]
[Route("api/staff/menu")]
[Authorize(Roles = "Staff")]
public class StaffMenuController : ControllerBase
{
    private readonly IMenuService _menuService;

    /// <summary>
    /// Constructor
    /// </summary>
    public StaffMenuController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    /// <summary>
    /// Get the full staff menu
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Returns all non-deleted menu items, including unavailable items.
    /// </remarks>
    /// <response code="200">Menu categories and items</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<MenuCategoryDto>), 200)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetMenu()
    {
        return Ok(await _menuService.GetMenuAsync(includeUnavailable: true));
    }

    /// <summary>
    /// Create a new menu item
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Creates a menu item in an existing category with a positive integer price in HUF.
    /// </remarks>
    /// <param name="request">New menu item details</param>
    /// <response code="201">Created menu item</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(MenuItemDto), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> CreateMenuItem(
        [FromBody] CreateMenuItemRequest request)
    {
        try
        {
            var result = await _menuService.CreateMenuItemAsync(request);

            return Created($"/api/Menu", result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse { Message = ex.Message });
        }
    }

    /// <summary>
    /// Update a menu item
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Does not change prices or names stored in existing orders.
    /// </remarks>
    /// <param name="id">Menu item ID</param>
    /// <param name="request">Updated menu item details</param>
    /// <response code="200">Updated menu item</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The menu item version is no longer current</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(MenuItemDto), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> UpdateMenuItem(
        int id,
        [FromBody] UpdateMenuItemRequest request)
    {
        try
        {
            var result = await _menuService.UpdateMenuItemAsync(
                id,
                request);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse { Message = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ErrorResponse { Message = "The menu item has changed. Reload it before editing." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse { Message = ex.Message });
        }
    }

    /// <summary>
    /// Remove a menu item
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Soft-deletes the menu item while preserving existing order data.
    /// </remarks>
    /// <param name="id">ID of the menu item to remove</param>
    /// <param name="version">Expected item version</param>
    /// <response code="400">Missing or invalid version</response>
    /// <response code="204">Menu item removed successfully</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The menu item version is no longer current</response>
    /// <response code="500">Unexpected server error</response>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> DeleteMenuItem(int id, [FromQuery, BindRequired, Range(0, int.MaxValue)] int version)
    {
        try
        {
            await _menuService.DeleteMenuItemAsync(id, version);

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse { Message = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ErrorResponse { Message = "The menu item has changed. Reload it before editing." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse { Message = ex.Message });
        }
    }

    /// <summary>
    /// Update menu item availability
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Unavailable items cannot be ordered but can be made available again.
    /// </remarks>
    /// <param name="id">Menu item ID</param>
    /// <param name="request">New availability status</param>
    /// <response code="200">Updated menu item</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The menu item version is no longer current</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPatch("{id:int}/availability")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(MenuItemDto), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> UpdateAvailability(
        int id,
        [FromBody] UpdateMenuItemAvailabilityRequest request)
    {
        try
        {
            var result = await _menuService.UpdateMenuItemAvailabilityAsync(
                id,
                request);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse { Message = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ErrorResponse { Message = "The menu item has changed. Reload it before editing." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse { Message = ex.Message });
        }
    }
}
