using RestaurantOrdering.DataAccess.Enums;
using System;
using System.Collections.Generic;

namespace RestaurantOrdering.DataAccess.Models;

public class Order
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public decimal TotalAmount { get; set; }

    public OrderStatus Status { get; set; }

    public string? RejectionReason { get; set; }

    public int TableSessionId { get; set; }

    public TableSession TableSession { get; set; } = null!;

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}