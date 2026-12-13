using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Staff login credentials
/// </summary>
public class StaffLoginRequest
{
    /// <summary>
    /// Staff member's email address
    /// </summary>
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Staff member's password
    /// </summary>
    [Required]
    public string Password { get; set; } = string.Empty;
}
