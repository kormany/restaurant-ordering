
using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Staff;

/// <summary>
/// Target order status
/// </summary>
public class UpdateOrderStatusRequest
{
    /// <summary>
    /// Order status: Submitted, Accepted, Prepared, Served or Rejected
    /// </summary>
    [Required]
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Rejection reason, required when rejecting an order
    /// </summary>
    [MaxLength(500)]
    public string? RejectionReason { get; set; }
}
