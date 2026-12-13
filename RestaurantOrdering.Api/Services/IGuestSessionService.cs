using RestaurantOrdering.Shared.DTOs.Guest;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Guest session service
/// </summary>
public interface IGuestSessionService
{
    /// <summary>
    /// Join an open table session
    /// </summary>
    Task<GuestSessionJoinResponse?> JoinAsync(
        GuestSessionJoinRequest request);
}