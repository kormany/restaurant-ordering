using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using RestaurantOrdering.Shared.DTOs;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Api.Services;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Controllers;

/// <summary>
/// Table management endpoints
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Staff")]
public class TablesController : ControllerBase
{
    private readonly ITableService _tableService;

    /// <summary>
    /// Constructor
    /// </summary>
    public TablesController(ITableService tableService)
    {
        _tableService = tableService;
    }

    /// <summary>
    /// List tables
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Includes the access code, open status and current session total for each table.
    /// </remarks>
    /// <response code="200">List of tables</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="500">Unexpected server error</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<RestaurantTableDto>), 200)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> GetTables()
    {
        var tables = await _tableService.GetTablesAsync();
        return Ok(tables);
    }

    /// <summary>
    /// Create a new table
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Creates a table with a unique name and a server-generated access code.
    /// </remarks>
    /// <param name="request">Name of the new table</param>
    /// <response code="201">Created table</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(RestaurantTableDto), 201)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> CreateTable(
        [FromBody] CreateTableRequest request)
    {
        try
        {
            var result = await _tableService.CreateTableAsync(request);

            return CreatedAtAction(
                nameof(GetTables),
                new { },
                result);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ErrorResponse { Message = exception.Message });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ErrorResponse { Message = exception.Message });
        }
    }

    /// <summary>
    /// Open a table
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. Creates a new session if the table has no open session.
    /// </remarks>
    /// <param name="request">ID of the table to open</param>
    /// <response code="200">New table session</response>
    /// <response code="400">Invalid request format or input data. The response includes a validation error message.</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    /// <response code="415">Unsupported media type</response>
    [HttpPost("open")]
    [ProducesResponseType(typeof(ProblemDetails), 415)]
    [ProducesResponseType(typeof(TableSessionResponse), 200)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> OpenTable(
    [FromBody] OpenTableRequest request)
    {
        try
        {
            var result = await _tableService.OpenTableAsync(
                request.RestaurantTableId);

            return Ok(result);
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
    /// Close a table
    /// </summary>
    /// <remarks>
    /// Requires the Staff role. A table can be closed only when all orders have been served or rejected and the expected session is still current.
    /// </remarks>
    /// <param name="id">ID of the table to close</param>
    /// <param name="sessionId">Expected current session ID</param>
    /// <response code="204">Table closed successfully</response>
    /// <response code="400">Missing or invalid session ID</response>
    /// <response code="401">Missing, invalid or expired token</response>
    /// <response code="403">The token does not grant the required permissions</response>
    /// <response code="404">Requested resource not found</response>
    /// <response code="409">The operation conflicts with the current state</response>
    /// <response code="500">Unexpected server error</response>
    [HttpPost("{id:int}/close")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ErrorResponse), 400)]
    [ProducesResponseType(typeof(void), 401)]
    [ProducesResponseType(typeof(void), 403)]
    [ProducesResponseType(typeof(ErrorResponse), 404)]
    [ProducesResponseType(typeof(ErrorResponse), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 500)]
    public async Task<IActionResult> CloseTable(int id, [FromQuery, BindRequired, Range(1, int.MaxValue)] int sessionId)
    {
        try
        {
            await _tableService.CloseTableAsync(id, sessionId);

            return NoContent();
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
