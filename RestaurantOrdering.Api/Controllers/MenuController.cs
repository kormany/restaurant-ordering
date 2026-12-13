using RestaurantOrdering.Shared.DTOs.Guest;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Api.Services;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Guest menu endpoints
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MenuController : ControllerBase
{
    private readonly IMenuService _menuService;

    /// <summary>
    /// Constructor
    /// </summary>
    public MenuController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    /// <summary>
    /// Get the guest menu
    /// </summary>
    /// <remarks>
    /// Public endpoint. Returns available, non-deleted menu items grouped by category.
    /// </remarks>
    /// <response code="200">Categories and available menu items</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<MenuCategoryDto>), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetMenu()
    {
        var menu = await _menuService.GetMenuAsync();

        return Ok(menu);
    }
}