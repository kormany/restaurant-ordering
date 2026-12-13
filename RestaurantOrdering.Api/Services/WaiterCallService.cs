using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Api.Hubs;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.DataAccess.Models;
using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Api.Services;

/// <summary>Manages the latest waiter call of each open session.</summary>
public class WaiterCallService(ApplicationDbContext context, RestaurantNotifications notifications)
{
    /// <summary>Read the current guest session's latest call.</summary>
    public async Task<List<WaiterCallDto>> GetGuestAsync(int sessionId)
    {
        var session = await OpenSessionAsync(sessionId);
        return session.WaiterCallId.HasValue ? [Map(session)] : [];
    }

    /// <summary>List active calls from open sessions.</summary>
    public async Task<List<WaiterCallDto>> GetStaffAsync()
    {
        var sessions = await context.TableSessions.AsNoTracking().Include(x => x.RestaurantTable)
            .Where(x => x.IsOpen && x.WaiterCallId != null && x.WaiterAcknowledgedAt == null)
            .OrderBy(x => x.WaiterCalledAt).ToListAsync();
        return sessions.Select(Map).ToList();
    }

    /// <summary>Create a call if no active call exists.</summary>
    public async Task<WaiterCallDto> CreateAsync(int sessionId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 200)
            throw new ArgumentException("A waiter call reason is required.");
        await using var transaction = await context.Database.BeginTransactionAsync();
        var session = await OpenSessionAsync(sessionId);
        if (session.WaiterCallId.HasValue && session.WaiterAcknowledgedAt == null)
            throw new InvalidOperationException("The table already has an active waiter call.");
        session.WaiterCallId = Guid.NewGuid();
        session.WaiterCallReason = reason.Trim();
        session.WaiterCalledAt = DateTime.UtcNow;
        session.WaiterAcknowledgedAt = null;
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        await notifications.WaiterCallsChangedAsync(sessionId);
        return Map(session);
    }

    /// <summary>Acknowledge exactly the identified active call.</summary>
    public async Task<WaiterCallDto> AcknowledgeAsync(int sessionId, Guid callId)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var session = await OpenSessionAsync(sessionId);
        if (session.WaiterCallId != callId || session.WaiterAcknowledgedAt != null)
            throw new InvalidOperationException("The waiter call is no longer active.");
        session.WaiterAcknowledgedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        await notifications.WaiterCallsChangedAsync(sessionId);
        return Map(session);
    }

    private async Task<TableSession> OpenSessionAsync(int sessionId)
    {
        var session = await context.TableSessions.Include(x => x.RestaurantTable).FirstOrDefaultAsync(x => x.Id == sessionId);
        if (session is null) throw new KeyNotFoundException("Session not found.");
        if (!session.IsOpen) throw new InvalidOperationException("The session is already closed.");
        return session;
    }

    private static WaiterCallDto Map(TableSession session) => new()
    {
        Id = session.WaiterCallId!.Value,
        SessionId = session.Id,
        TableName = session.RestaurantTable.Name,
        Reason = session.WaiterCallReason ?? string.Empty,
        CalledAt = session.WaiterCalledAt!.Value,
        AcknowledgedAt = session.WaiterAcknowledgedAt
    };
}
