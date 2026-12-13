using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Api.Services;
using RestaurantOrdering.Shared.DTOs;
using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>Waiter calls scoped to open table sessions.</summary>
[ApiController]
[Route("api")]
[Authorize]
[ProducesResponseType(typeof(void), 401)]
[ProducesResponseType(typeof(void), 403)]
[ProducesResponseType(typeof(ErrorResponse), 404)]
[ProducesResponseType(typeof(ErrorResponse), 409)]
public class WaiterCallsController(WaiterCallService service) : ControllerBase
{
    /// <summary>Read the latest call of the guest's current open session (zero or one item).</summary>
    [HttpGet("guest/waiter-calls")]
    [Authorize(Roles = "Guest")]
    [ProducesResponseType(typeof(List<WaiterCallDto>), 200)]
    public Task<IActionResult> GetGuest() => WithGuestAsync(async id => Ok(await service.GetGuestAsync(id)));

    /// <summary>Create a waiter call for the guest's session; only one active call is allowed.</summary>
    [HttpPost("guest/waiter-calls")]
    [Authorize(Roles = "Guest")]
    [ProducesResponseType(typeof(WaiterCallDto), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    public Task<IActionResult> Create(CreateWaiterCallRequest request) => WithGuestAsync(async id =>
        StatusCode(201, await service.CreateAsync(id, request.Reason)));

    /// <summary>List active waiter calls of all open sessions.</summary>
    [HttpGet("staff/waiter-calls")]
    [Authorize(Roles = "Staff")]
    [ProducesResponseType(typeof(List<WaiterCallDto>), 200)]
    public async Task<IActionResult> GetStaff() => Ok(await service.GetStaffAsync());

    /// <summary>Acknowledge an active call identified by session and call IDs.</summary>
    [HttpPost("staff/waiter-calls/{sessionId:int}/{callId:guid}/acknowledge")]
    [Authorize(Roles = "Staff")]
    [ProducesResponseType(typeof(WaiterCallDto), 200)]
    public Task<IActionResult> Acknowledge(int sessionId, Guid callId) => ExecuteAsync(async () =>
        Ok(await service.AcknowledgeAsync(sessionId, callId)));

    private Task<IActionResult> WithGuestAsync(Func<int, Task<IActionResult>> action) =>
        int.TryParse(User.FindFirst("table_session_id")?.Value, out var id)
            ? ExecuteAsync(() => action(id)) : Task.FromResult<IActionResult>(Forbid());

    private async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ArgumentException exception) { return BadRequest(new ErrorResponse { Message = exception.Message }); }
        catch (KeyNotFoundException exception) { return NotFound(new ErrorResponse { Message = exception.Message }); }
        catch (InvalidOperationException exception) { return Conflict(new ErrorResponse { Message = exception.Message }); }
    }
}