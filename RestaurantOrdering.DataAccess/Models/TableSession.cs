using System;
using System.Collections.Generic;

namespace RestaurantOrdering.DataAccess.Models;

public class TableSession
{
    public int Id { get; set; }

    public DateTime OpenedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public bool IsOpen { get; set; }

    public Guid? WaiterCallId { get; set; }

    public string? WaiterCallReason { get; set; }

    public DateTime? WaiterCalledAt { get; set; }

    public DateTime? WaiterAcknowledgedAt { get; set; }

    public int RestaurantTableId { get; set; }

    public RestaurantTable RestaurantTable { get; set; } = null!;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}