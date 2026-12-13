
using RestaurantOrdering.Shared.DTOs.Staff;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Table management service
/// </summary>
public interface ITableService
{
    /// <summary>
    /// Get tables
    /// </summary>
    Task<List<RestaurantTableDto>> GetTablesAsync();

    /// <summary>
    /// Create a new table
    /// </summary>
    Task<RestaurantTableDto> CreateTableAsync(CreateTableRequest request);

    /// <summary>
    /// Open a table
    /// </summary>
    Task<TableSessionResponse?> OpenTableAsync(int restaurantTableId);

    /// <summary>
    /// Close a table
    /// </summary>
    Task CloseTableAsync(int restaurantTableId, int sessionId);
}
