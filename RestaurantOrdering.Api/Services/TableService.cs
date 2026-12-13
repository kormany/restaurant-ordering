using RestaurantOrdering.Api.Hubs;

using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.DataAccess.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Table management service
/// </summary>
public class TableService : ITableService
{
    private readonly ApplicationDbContext _context;
    private readonly RestaurantNotifications _notifications;

    /// <summary>
    /// Constructor
    /// </summary>
    public TableService(ApplicationDbContext context, RestaurantNotifications notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    /// <inheritdoc />
    public async Task<List<RestaurantTableDto>> GetTablesAsync()
    {
        return await _context.RestaurantTables
            .AsNoTracking()
            .OrderBy(table => table.Name)
            .Select(table => new RestaurantTableDto
            {
                Id = table.Id,
                Name = table.Name,
                AccessCode = table.AccessCode,
                IsOpen = table.Sessions.Any(session => session.IsOpen),

                CurrentSessionId = table.Sessions
                    .Where(session => session.IsOpen)
                    .Select(session => (int?)session.Id)
                    .FirstOrDefault(),

                OpenedAt = table.Sessions
                    .Where(session => session.IsOpen)
                    .Select(session => (DateTime?)session.OpenedAt)
                    .FirstOrDefault(),

                CurrentSessionTotal = table.Sessions
                    .Where(session => session.IsOpen)
                    .SelectMany(session => session.Orders)
                    .Where(order =>
                        order.Status != RestaurantOrdering.Shared.Enums.OrderStatus.Rejected)
                    .Select(order => (decimal?)order.TotalAmount)
                    .Sum() ?? 0m
            })
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<RestaurantTableDto> CreateTableAsync(
        CreateTableRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var name = request.Name.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Table name must not be empty.");
        }

        var nameExists = await _context.RestaurantTables
            .AnyAsync(table => table.Name.ToLower() == name.ToLower());

        if (nameExists)
        {
            throw new InvalidOperationException(
                "A table with this name already exists.");
        }

        var accessCode = await TableAccessCodeGenerator.GenerateAsync(_context);

        var table = new RestaurantTable
        {
            Name = name,
            AccessCode = accessCode
        };

        _context.RestaurantTables.Add(table);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.TablesChangedAsync();

        return new RestaurantTableDto
        {
            Id = table.Id,
            Name = table.Name,
            AccessCode = table.AccessCode,
            IsOpen = false,
            OpenedAt = null,
            CurrentSessionTotal = 0m
        };
    }

    /// <inheritdoc />
    public async Task<TableSessionResponse?> OpenTableAsync(
        int restaurantTableId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var table = await _context.RestaurantTables
            .Include(table => table.Sessions)
            .FirstOrDefaultAsync(table => table.Id == restaurantTableId);

        if (table == null)
            throw new KeyNotFoundException("Table not found.");

        if (table.Sessions.Any(session => session.IsOpen))
            throw new InvalidOperationException(
                "The table is already open.");

        var session = new TableSession
        {
            RestaurantTableId = table.Id,
            OpenedAt = DateTime.UtcNow,
            IsOpen = true
        };

        _context.TableSessions.Add(session);

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            _context.Entry(session).State = EntityState.Detached;

            throw new InvalidOperationException(
                "Could not open the table session.");
        }

        await _notifications.TablesChangedAsync();

        return new TableSessionResponse
        {
            SessionId = session.Id,
            RestaurantTableId = table.Id,
            TableName = table.Name,
            OpenedAt = session.OpenedAt,
            AccessCode = table.AccessCode
        };
    }

    /// <inheritdoc />
    public async Task CloseTableAsync(int restaurantTableId, int sessionId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var tableExists = await _context.RestaurantTables
            .AnyAsync(table => table.Id == restaurantTableId);

        if (!tableExists)
        {
            throw new KeyNotFoundException(
                "Table not found.");
        }

        var session = await _context.TableSessions
            .Include(session => session.Orders)
            .Where(session =>
                session.RestaurantTableId == restaurantTableId &&
                session.IsOpen)
            .FirstOrDefaultAsync();

        if (session == null)
        {
            throw new InvalidOperationException(
                "The table has no open session.");
        }

        if (session.Id != sessionId)
            throw new InvalidOperationException("The current table session has changed.");

        var hasUnfinishedOrders = session.Orders.Any(order =>
            order.Status != RestaurantOrdering.Shared.Enums.OrderStatus.Served &&
            order.Status != RestaurantOrdering.Shared.Enums.OrderStatus.Rejected);

        if (hasUnfinishedOrders)
        {
            throw new InvalidOperationException(
                "The table cannot be closed because some orders are still pending.");
        }

        session.IsOpen = false;
        session.ClosedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await _notifications.SessionClosedAsync(session.Id);

    }
}
