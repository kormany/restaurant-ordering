using RestaurantOrdering.Shared.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Api.Services;
using RestaurantOrdering.Shared.Enums;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Staff order management endpoints
/// </summary>
[ApiController]
[Route("api/staff/orders")]
[Authorize(Roles = "Staff")]
public class StaffOrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    /// <summary>
    /// Constructor
    /// </summary>
    public StaffOrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>
    /// List orders
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Returns orders in chronological order, optionally filtered by status.
    /// </remarks>
    /// <param name="status">Optional status: Submitted, Accepted, Prepared, Served or Rejected</param>
    /// <response code="200">Orders matching the filter</response>
    /// <response code="400">Unknown order status</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<StaffOrderResponseDto>), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? status)
    {
        OrderStatus? parsedStatus = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OrderStatus>(
                status,
                true,
                out var result) ||
                !Enum.IsDefined(result))
            {
                return BadRequest(new ErrorResponse { Message = "Invalid order status." });
            }

            parsedStatus = result;
        }

        var orders = await _orderService.GetStaffOrdersAsync(
            parsedStatus);

        return Ok(orders);
    }

    /// <summary>
    /// Update an order's status
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Only valid status transitions are allowed. A reason is required when rejecting an order.
    /// </remarks>
    /// <param name="id">Order ID</param>
    /// <param name="request">Target status and rejection reason, if applicable</param>
    /// <response code="200">Updated order</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPut("{id:int}/status")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(StaffOrderResponseDto), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> UpdateOrderStatus(
        int id,
        [FromBody] UpdateOrderStatusRequest request)
    {
        try
        {
            var result = await _orderService.UpdateOrderStatusAsync(
                id,
                request);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse { Message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse { Message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse { Message = ex.Message });
        }
    }
}