using RestaurantOrdering.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Api.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Guest order endpoints
/// </summary>
[ApiController]
[Route("api/guest/orders")]
[Authorize(Roles = "Guest")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    /// <summary>
    /// Constructor
    /// </summary>
    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>
    /// Submit an order
    /// </summary>
    /// <remarks>
    /// Requires the Guest role. Creates an order for the open session identified by the token. Prices are calculated on the server. When an optional request ID is reused with identical items, the existing order is returned without creating a duplicate.
    /// </remarks>
    /// <param name="request">Menu item IDs, quantities and notes</param>
    /// <response code="201">Created order</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(OrderResponseDto), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> CreateOrder(
        CreateOrderRequest request)
    {
        var sessionIdClaim = User.FindFirst("table_session_id")?.Value;

        if (!int.TryParse(sessionIdClaim, out var sessionId))
            return Forbid();

        try
        {
            var result = await _orderService.CreateOrderAsync(
                sessionId, request);

            return StatusCode(
                StatusCodes.Status201Created,
                result);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ErrorResponse { Message = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ErrorResponse { Message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ErrorResponse { Message = exception.Message });
        }
    }

    /// <summary>
    /// Get orders in the session
    /// </summary>
    /// <remarks>
    /// Requires the Guest role. Returns only orders from the open session identified by the token.
    /// </remarks>
    /// <response code="200">Orders in the session</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<OrderResponseDto>), 200)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetOrders()
    {
        var sessionIdClaim = User.FindFirst("table_session_id")?.Value;

        if (!int.TryParse(sessionIdClaim, out var sessionId))
            return Forbid();

        try
        {
            var orders = await _orderService.GetSessionOrdersAsync(sessionId);
            return Ok(orders);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ErrorResponse { Message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ErrorResponse { Message = exception.Message });
        }
    }

    /// <summary>
    /// Get the session summary
    /// </summary>
    /// <remarks>
    /// Requires the Guest role. Calculates the amount payable, excluding rejected orders.
    /// </remarks>
    /// <response code="200">Session summary</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet("session-summary")]
    [ProducesResponseType(typeof(GuestSessionSummaryDto), 200)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetSessionSummary()
    {
        var sessionIdClaim = User.FindFirst("table_session_id")?.Value;

        if (!int.TryParse(sessionIdClaim, out var sessionId))
            return Forbid();

        try
        {
            var summary = await _orderService.GetSessionSummaryAsync(sessionId);
            return Ok(summary);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ErrorResponse { Message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ErrorResponse { Message = exception.Message });
        }
    }
}