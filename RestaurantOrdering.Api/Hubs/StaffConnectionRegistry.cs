using System.Collections.Concurrent;

namespace RestaurantOrdering.Api.Hubs;

/// <summary>
/// Tracks live connections for each individual staff login on this server
/// </summary>
public sealed class StaffConnectionRegistry(ILogger<StaffConnectionRegistry> logger)
{
    private readonly ConcurrentDictionary<string, (Guid TokenId, Action Abort)> _connections = new();

    /// <summary>
    /// Register the connection's abort callback
    /// </summary>
    public void Add(string connectionId, Guid tokenId, Action abort)
        => _connections[connectionId] = (tokenId, abort);

    /// <summary>
    /// Remove a disconnected connection
    /// </summary>
    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    /// <summary>
    /// Disconnect only connections authenticated with the revoked token
    /// </summary>
    public void Disconnect(Guid tokenId)
    {
        foreach (var connection in _connections)
        {
            if (connection.Value.TokenId == tokenId && _connections.TryRemove(connection.Key, out var removed))
            {
                try { removed.Abort(); }
                catch (Exception exception) { logger.LogWarning(exception, "Could not abort a revoked staff connection."); }
            }
        }
    }
}
