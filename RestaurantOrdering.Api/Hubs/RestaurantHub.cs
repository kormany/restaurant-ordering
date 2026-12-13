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

    /// <summary>
    /// Constructor
    /// </summary>
    public RestaurantHub(ApplicationDbContext context)
    {
        _context = context;
    }

    internal const string StaffGroup = "staff";
    internal static string SessionGroup(int sessionId) => $"session-{sessionId}";

    /// <summary>
    /// Subscribe to notifications according to the authenticated token
    /// </summary>
    public async Task SubscribeAsync()
    {
        if (Context.User?.IsInRole("Staff") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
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

    private Task<bool> IsOpenAsync(int sessionId) => _context.TableSessions
        .AnyAsync(session => session.Id == sessionId && session.IsOpen, Context.ConnectionAborted);
}
