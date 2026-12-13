using System.Linq.Expressions;
using RestaurantOrdering.Api.Hubs;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.Shared.Enums;
using RestaurantOrdering.DataAccess.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Order processing service
/// </summary>
public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _context;
    private readonly RestaurantNotifications _notifications;

    private static readonly Expression<Func<Order, OrderResponseDto>> GuestOrderProjection = order => new OrderResponseDto
    {
        Id = order.Id,
        CreatedAt = order.CreatedAt,
        TotalAmount = order.TotalAmount,
        Status = order.Status.ToString(),
        RejectionReason = order.RejectionReason,

        Items = order.Items.Select(item => new OrderItemResponseDto
        {
            MenuItemId = item.MenuItemId,
            ItemName = item.ItemName,
            UnitPrice = item.UnitPrice,
            Quantity = item.Quantity,
            Subtotal = item.UnitPrice * item.Quantity,
            Note = item.Note
        }).ToList()
    };
    private static readonly Func<Order, OrderResponseDto> MapGuestOrder = GuestOrderProjection.Compile();

    private static readonly Expression<Func<Order, StaffOrderResponseDto>> StaffOrderProjection = order => new StaffOrderResponseDto
    {
        Id = order.Id,
        SessionId = order.TableSessionId,
        IsSessionOpen = order.TableSession.IsOpen,
        TableName = order.TableSession.RestaurantTable.Name,
        CreatedAt = order.CreatedAt,
        TotalAmount = order.TotalAmount,
        Status = order.Status.ToString(),
        RejectionReason = order.RejectionReason,
        Items = order.Items.Select(item => new StaffOrderItemDto
        {
            MenuItemId = item.MenuItemId,
            ItemName = item.ItemName,
            UnitPrice = item.UnitPrice,
            Quantity = item.Quantity,
            Subtotal = item.UnitPrice * item.Quantity,
            Note = item.Note
        }).ToList()
    };
    private static readonly Func<Order, StaffOrderResponseDto> MapStaffOrder = StaffOrderProjection.Compile();


    /// <summary>
    /// Constructor
    /// </summary>
    public OrderService(ApplicationDbContext context, RestaurantNotifications notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    /// <inheritdoc />
    public async Task<OrderResponseDto> CreateOrderAsync(
        int sessionId,
        CreateOrderRequest request)
    {
        if (request.Items == null || request.Items.Count == 0)
            throw new ArgumentException("An order must contain at least one item.");

        var items = request.Items.OfType<CreateOrderItemRequest>().ToList();

        if (items.Count != request.Items.Count)
            throw new ArgumentException("An order cannot contain a null item.");

        if (items.Any(item => item.MenuItemId <= 0))
            throw new ArgumentException("Invalid menu item ID.");

        if (items.Any(item => item.Quantity < 1 || item.Quantity > 20))
            throw new ArgumentException("Quantity must be between 1 and 20.");

        if (items.Any(item => item.Note?.Length > 500))
            throw new ArgumentException("The note must not exceed 500 characters.");

        if (items
            .GroupBy(item => item.MenuItemId)
            .Any(group => group.Count() > 1))
        {
            throw new ArgumentException(
                "Each menu item may appear only once in an order.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await _context.TableSessions
            .FirstOrDefaultAsync(session => session.Id == sessionId);

        if (session == null)
            throw new KeyNotFoundException("Session not found.");

        if (!session.IsOpen)
            throw new InvalidOperationException(
                "The session is already closed.");

        if (request.RequestId == Guid.Empty)
            throw new ArgumentException("The order request ID must not be empty.");

        if (request.RequestId is { } requestId)
        {
            var existing = await _context.Orders.AsNoTracking().Include(order => order.Items)
                .SingleOrDefaultAsync(order => order.TableSessionId == sessionId && order.RequestId == requestId);
            if (existing is not null)
            {
                if (existing.Items.Count != items.Count || items.Any(item => !existing.Items.Any(saved =>
                    saved.MenuItemId == item.MenuItemId && saved.Quantity == item.Quantity &&
                    (saved.Note ?? string.Empty) == (item.Note?.Trim() ?? string.Empty))))
                    throw new InvalidOperationException("This order request ID was already used with different items.");

                await transaction.CommitAsync();
                return MapGuestOrder(existing);
            }
        }

        var requestedIds = items
            .Select(item => item.MenuItemId)
            .ToList();

        var menuItems = await _context.MenuItems
            .Where(item => requestedIds.Contains(item.Id))
            .ToListAsync();

        if (menuItems.Count != requestedIds.Count)
            throw new ArgumentException(
                "The order contains one or more nonexistent menu items.");

        if (menuItems.Any(item => !item.IsAvailable || item.IsDeleted))
            throw new InvalidOperationException(
                "The order contains one or more unavailable or deleted menu items.");

        var order = new Order
        {
            RequestId = request.RequestId,
            CreatedAt = DateTime.UtcNow,
            TableSessionId = sessionId,
            Status = OrderStatus.Submitted,
            Items = new List<OrderItem>()
        };

        foreach (var requestedItem in items)
        {
            var menuItem = menuItems.First(
                item => item.Id == requestedItem.MenuItemId);

            order.Items.Add(new OrderItem
            {
                MenuItemId = menuItem.Id,
                ItemName = menuItem.Name,
                UnitPrice = menuItem.Price,
                Quantity = requestedItem.Quantity,
                Note = requestedItem.Note?.Trim()
            });
        }

        order.TotalAmount = order.Items.Sum(
            item => item.UnitPrice * item.Quantity);

        _context.Orders.Add(order);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.OrdersChangedAsync(sessionId);

        return MapGuestOrder(order);
    }

    /// <inheritdoc />
    public async Task<List<OrderResponseDto>> GetSessionOrdersAsync(
    int sessionId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await _context.TableSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(session => session.Id == sessionId);

        if (session == null)
            throw new KeyNotFoundException("Session not found.");

        if (!session.IsOpen)
            throw new InvalidOperationException(
                "The session is already closed.");

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(order => order.TableSessionId == sessionId)
            .OrderBy(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .Select(GuestOrderProjection)
            .ToListAsync();

        await transaction.CommitAsync();
        return orders;
    }

    /// <inheritdoc />
    public async Task<GuestSessionSummaryDto> GetSessionSummaryAsync(
        int sessionId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var session = await _context.TableSessions
            .AsNoTracking()
            .Include(session => session.RestaurantTable)
            .FirstOrDefaultAsync(session => session.Id == sessionId);

        if (session == null)
            throw new KeyNotFoundException("Session not found.");

        if (!session.IsOpen)
            throw new InvalidOperationException(
                "The session is already closed.");

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(order =>
                order.TableSessionId == sessionId &&
                order.Status != OrderStatus.Rejected)
            .Select(order => order.TotalAmount)
            .ToListAsync();

        await transaction.CommitAsync();

        return new GuestSessionSummaryDto
        {
            SessionId = session.Id,
            TableName = session.RestaurantTable.Name,
            OpenedAt = session.OpenedAt,
            OrderCount = orders.Count,
            TotalAmount = orders.Sum()
        };
    }

    /// <inheritdoc />
    public async Task<List<StaffOrderResponseDto>> GetStaffOrdersAsync(
    OrderStatus? status)
    {
        var query = _context.Orders
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(order => order.Status == status.Value);
        }

        return await query
            .OrderBy(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .Select(StaffOrderProjection)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<StaffOrderResponseDto> UpdateOrderStatusAsync(
    int orderId,
    UpdateOrderStatusRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!Enum.TryParse<OrderStatus>(
            request.Status,
            true,
            out var newStatus) ||
            !Enum.IsDefined(newStatus))
        {
            throw new ArgumentException("Invalid order status.");
        }

        var order = await _context.Orders
            .Include(order => order.TableSession)
                .ThenInclude(session => session.RestaurantTable)
            .Include(order => order.Items)
            .FirstOrDefaultAsync(order => order.Id == orderId);

        if (order == null)
        {
            throw new KeyNotFoundException("Order not found.");
        }

        var isValidTransition =
            (order.Status == OrderStatus.Submitted &&
             newStatus == OrderStatus.Accepted) ||

            (order.Status == OrderStatus.Accepted &&
             newStatus == OrderStatus.Prepared) ||

            (order.Status == OrderStatus.Prepared &&
             newStatus == OrderStatus.Served) ||

            (order.Status == OrderStatus.Submitted &&
             newStatus == OrderStatus.Rejected);

        if (!isValidTransition)
        {
            throw new InvalidOperationException(
                "The order cannot transition to this status.");
        }

        if (newStatus == OrderStatus.Rejected)
        {
            if (string.IsNullOrWhiteSpace(request.RejectionReason))
            {
                throw new ArgumentException(
                    "A rejection reason is required.");
            }

            order.RejectionReason = request.RejectionReason.Trim();
        }
        else
        {
            order.RejectionReason = null;
        }

        order.Status = newStatus;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.OrderStatusChangedAsync(order.TableSessionId, order.Id, order.Status.ToString(), order.RejectionReason);

        return MapStaffOrder(order);
    }
}
