using System.ComponentModel.DataAnnotations;

namespace RestaurantOrdering.Shared.DTOs.Guest;

/// <summary>Latest waiter call for an open table session.</summary>
public class WaiterCallDto
{
    /// <summary>Unique call identifier.</summary>
    public Guid Id { get; set; }
    /// <summary>Table session identifier.</summary>
    public int SessionId { get; set; }
    /// <summary>Table display name.</summary>
    public string TableName { get; set; } = string.Empty;
    /// <summary>Reason for calling the waiter.</summary>
    public string Reason { get; set; } = string.Empty;
    /// <summary>UTC call creation time.</summary>
    public DateTime CalledAt { get; set; }
    /// <summary>UTC acknowledgement time; null while active.</summary>
    public DateTime? AcknowledgedAt { get; set; }
}

/// <summary>Request to call a waiter.</summary>
public class CreateWaiterCallRequest
{
    /// <summary>Nonempty reason, up to 200 characters.</summary>
    [Required, StringLength(200)]
    public string Reason { get; set; } = string.Empty;
}
