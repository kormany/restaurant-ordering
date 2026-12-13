using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// New table details
/// </summary>
public class CreateTableRequest
{
    /// <summary>
    /// Display name
    /// </summary>
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;
}
