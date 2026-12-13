using RestaurantOrdering.Shared.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Api.Services;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Guest session endpoints
/// </summary>
[ApiController]
[Route("api/guest/sessions")]
public class GuestSessionsController : ControllerBase
{
    private readonly IGuestSessionService _guestSessionService;

    /// <summary>
    /// Constructor
    /// </summary>
    public GuestSessionsController(
        IGuestSessionService guestSessionService)
    {
        _guestSessionService = guestSessionService;
    }

    /// <summary>
    /// Join a table session
    /// </summary>
    /// <remarks>
    /// Public endpoint. Issues a guest bearer token only for an open session.
    /// </remarks>
    /// <param name="request">Permanent table access code</param>
    /// <response code="200">Session joined successfully</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="404">Invalid access code or closed table</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost("join")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(GuestSessionJoinResponse), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> Join(
    [FromBody] GuestSessionJoinRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.AccessCode))
        {
            return BadRequest(new ErrorResponse { Message = "Table access code is required." });
        }

        if (request.AccessCode.Trim().Length < 6)
        {
            return BadRequest(new ErrorResponse { Message = "Table access code must be at least 6 characters long." });
        }

        var result = await _guestSessionService.JoinAsync(request);

        if (result == null)
        {
            return NotFound(new ErrorResponse { Message = "The table access code is invalid or the table has no open session." });
        }

        return Ok(result);
    }
}