using System.Text.Json;
using Microsoft.JSInterop;
using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public sealed class PendingOrderStorage(IJSRuntime js)
{
    private static string Key(int sessionId) => $"restaurant-ordering.pending-order.{sessionId}";

    public async Task<CreateOrderRequest?> LoadAsync(int sessionId)
    {
        try
        {
            var value = await js.InvokeAsync<string?>("sessionStorage.getItem", Key(sessionId));
            if (value is null) return null;
            var request = JsonSerializer.Deserialize<CreateOrderRequest>(value);
            if (request is null || request.RequestId is not Guid id || id == Guid.Empty || request.Items is not { Count: > 0 })
                throw new JsonException("Invalid pending order.");
            return request;
        }
        catch (Exception exception) when (exception is JSException or JsonException or InvalidOperationException)
        {
            throw new HttpRequestException("A korábbi rendelési kísérlet nem olvasható a böngésző tárhelyéről.", exception);
        }
    }

    public async Task SaveAsync(int sessionId, CreateOrderRequest request)
    {
        try
        {
            await js.InvokeVoidAsync("sessionStorage.setItem", Key(sessionId), JsonSerializer.Serialize(request));
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException)
        {
            throw new HttpRequestException("A rendelés biztonságos mentése a böngészőben nem sikerült.", exception);
        }
    }

    public async Task RemoveAsync(int sessionId)
    {
        try
        {
            await js.InvokeVoidAsync("sessionStorage.removeItem", Key(sessionId));
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException)
        {
            throw new HttpRequestException("A korábbi rendelési kísérlet törlése a böngészőből nem sikerült.", exception);
        }
    }
}
