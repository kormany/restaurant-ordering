namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Table opening request
/// </summary>
public class OpenTableRequest
{
    /// <summary>
    /// Table ID
    /// </summary>
    public required int RestaurantTableId { get; set; }
}
