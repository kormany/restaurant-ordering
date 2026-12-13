using System.Net;
using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class GuestService(ApiClient api, SessionState session)
{
    public Task<List<MenuCategoryDto>> GetMenuAsync()
        => api.GetAsync<List<MenuCategoryDto>>("api/Menu");

    public Task<GuestSessionSummaryDto> GetSessionSummaryAsync()
        => ReadSessionAsync<GuestSessionSummaryDto>("api/guest/orders/session-summary");

    public Task<List<OrderResponseDto>> GetOrdersAsync()
        => ReadSessionAsync<List<OrderResponseDto>>("api/guest/orders");

    public async Task<OrderResponseDto> CreateOrderAsync(CreateOrderRequest request)
    {
        var guest = CurrentGuest;
        try
        {
            return await api.PostAsync<OrderResponseDto>("api/guest/orders", request, guest.Token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            InvalidateSession(guest);
            throw;
        }
    }

    private GuestSessionJoinResponse CurrentGuest => session.Guest
        ?? throw new HttpRequestException("Először csatlakozz egy asztalhoz.", null, HttpStatusCode.Unauthorized);

    private async Task<T> ReadSessionAsync<T>(string path)
    {
        var guest = CurrentGuest;
        try
        {
            return await api.GetAsync<T>(path, guest.Token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized
            or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
        {
            InvalidateSession(guest);
            throw new HttpRequestException("Az asztal munkamenete lezárult vagy lejárt. Csatlakozz újra.", exception, exception.StatusCode);
        }
    }

    private void InvalidateSession(GuestSessionJoinResponse guest)
    {
        if (session.Guest?.Token == guest.Token)
            session.LeaveTable();
    }
}
