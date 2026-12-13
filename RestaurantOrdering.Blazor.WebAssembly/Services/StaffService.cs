using System.Net;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class StaffService(ApiClient api, SessionState session)
{
    public async Task<List<RestaurantTableDto>> GetTablesAsync()
    {
        var staff = session.Staff
            ?? throw new HttpRequestException("Először jelentkezz be.", null, HttpStatusCode.Unauthorized);
        try
        {
            return await api.GetAsync<List<RestaurantTableDto>>("api/Tables", staff.Token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            session.Logout();
            throw;
        }
    }
}
