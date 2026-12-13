
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.Shared.Enums;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Order processing service
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Create an order for an open session
    /// </summary>
    Task<OrderResponseDto> CreateOrderAsync(
        int sessionId,
        CreateOrderRequest request);

    /// <summary>
    /// Get orders in an open session
    /// </summary>
    Task<List<OrderResponseDto>> GetSessionOrdersAsync(
        int sessionId);

    /// <summary>
    /// Session summary
    /// </summary>
    Task<GuestSessionSummaryDto> GetSessionSummaryAsync(
        int sessionId);

    /// <summary>
    /// Get orders for staff
    /// </summary>
    Task<List<StaffOrderResponseDto>> GetStaffOrdersAsync(
        OrderStatus? status);

    /// <summary>
    /// Update the order status
    /// </summary>
    Task<StaffOrderResponseDto> UpdateOrderStatusAsync(
        int orderId,
        UpdateOrderStatusRequest request);
}
