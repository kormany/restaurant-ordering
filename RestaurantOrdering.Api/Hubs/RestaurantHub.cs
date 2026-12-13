using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.Shared.SignalR;

namespace RestaurantOrdering.Api.Hubs;

/// <summary>
/// Real-time communication for staff and guests
/// </summary>
[Authorize(Roles = "Staff,Guest")]
public class RestaurantHub : Hub<IRestaurantClient>
{
    private readonly ApplicationDbContext _context;
    private readonly StaffConnectionRegistry _connections;

    /// <summary>
    /// Constructor
    /// </summary>
    public RestaurantHub(ApplicationDbContext context, StaffConnectionRegistry connections)
    {
        _context = context;
        _connections = connections;
    }

    internal const string StaffGroup = "staff";
    internal static string SessionGroup(int sessionId) => $"session-{sessionId}";

    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Staff") == true)
        {
            if (!Guid.TryParse(Context.User.FindFirst("staff_token_id")?.Value, out var tokenId))
            {
                Context.Abort();
                return;
            }
            _connections.Add(Context.ConnectionId, tokenId, Context.Abort);
            // Authentication and registration may race with logout. Recheck after registration.
            if (!await IsStaffTokenActiveAsync(tokenId))
            {
                _connections.Remove(Context.ConnectionId);
                Context.Abort();
                return;
            }
        }
        await base.OnConnectedAsync();
    }

    /// <inheritdoc />
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _connections.Remove(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Subscribe to notifications according to the authenticated token
    /// </summary>
    public async Task SubscribeAsync()
    {
        if (Context.User?.IsInRole("Staff") == true)
        {
            if (!Guid.TryParse(Context.User.FindFirst("staff_token_id")?.Value, out var tokenId) || !await IsStaffTokenActiveAsync(tokenId))
                throw new HubException("The staff login is no longer active.");
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
            if (!await IsStaffTokenActiveAsync(tokenId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, StaffGroup);
                Context.Abort();
                throw new HubException("The staff login is no longer active.");
            }
            return;
        }

        if (Context.User?.IsInRole("Guest") != true ||
            !int.TryParse(Context.User.FindFirst("table_session_id")?.Value, out var sessionId) ||
            !await IsOpenAsync(sessionId))
            throw new HubException("The session is not open or access is denied.");

        var group = SessionGroup(sessionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);

        // The session may have closed while the connection was joining the group.
        if (!await IsOpenAsync(sessionId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, group);
            throw new HubException("The session is closed.");
        }
    }

    private Task<bool> IsStaffTokenActiveAsync(Guid tokenId) => _context.StaffTokens
        .AsNoTracking().AnyAsync(token => token.Id == tokenId && token.ExpiresAt > DateTime.UtcNow, Context.ConnectionAborted);

    private Task<bool> IsOpenAsync(int sessionId) => _context.TableSessions
        .AnyAsync(session => session.Id == sessionId && session.IsOpen, Context.ConnectionAborted);
}
