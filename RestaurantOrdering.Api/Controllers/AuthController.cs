using RestaurantOrdering.Shared.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Api.Services;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Staff authentication endpoints
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    /// <summary>
    /// Constructor
    /// </summary>
    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Log in as a staff member
    /// </summary>
    /// <remarks>
    /// Public endpoint. Returns a staff bearer token after successful ASP.NET Identity authentication.
    /// </remarks>
    /// <param name="request">Staff member's email address and password</param>
    /// <response code="200">Login successful</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Invalid credentials</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost("login")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(StaffLoginResponse), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 401)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> Login(StaffLoginRequest request)
    {
        var result = await _authService.LoginAsync(request);

        if (result == null)
            return Unauthorized(new ErrorResponse { Message = "Invalid email address or password." });

        return Ok(result);
    }
}