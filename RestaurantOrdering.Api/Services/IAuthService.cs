using RestaurantOrdering.Shared.DTOs.Staff;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Staff authentication service
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Validate staff credentials
    /// </summary>
    Task<StaffLoginResponse?> LoginAsync(StaffLoginRequest request);
}