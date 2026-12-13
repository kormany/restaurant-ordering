using System.Net;
using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class GuestService(ApiClient api, SessionState session)
{
    public Task<List<MenuCategoryDto>> GetMenuAsync()
        => api.GetAsync<List<MenuCategoryDto>>("api/Menu");

    public async Task<GuestSessionSummaryDto> GetSessionSummaryAsync()
    {
        var guest = session.Guest
            ?? throw new HttpRequestException("Először csatlakozz egy asztalhoz.", null, HttpStatusCode.Unauthorized);
        try
        {
            return await api.GetAsync<GuestSessionSummaryDto>("api/guest/orders/session-summary", guest.Token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized
            or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
        {
            session.LeaveTable();
            throw new HttpRequestException("Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.", exception, exception.StatusCode);
        }
    }
}
