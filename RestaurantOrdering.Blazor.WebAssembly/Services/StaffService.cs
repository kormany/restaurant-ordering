using System.Net;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class StaffService(ApiClient api, SessionState session)
{
    public Task<List<RestaurantTableDto>> GetTablesAsync()
        => WithStaffAsync(token => api.GetAsync<List<RestaurantTableDto>>("api/Tables", token));

    public Task<RestaurantTableDto> CreateTableAsync(string name)
        => WithStaffAsync(token => api.PostAsync<RestaurantTableDto>("api/Tables",
            new CreateTableRequest { Name = name }, token));

    public Task<TableSessionResponse> OpenTableAsync(int id)
        => WithStaffAsync(token => api.PostAsync<TableSessionResponse>("api/Tables/open",
            new OpenTableRequest { RestaurantTableId = id }, token));

    public Task CloseTableAsync(int id, int sessionId)
        => WithStaffAsync(token => api.PostNoContentAsync($"api/Tables/{id}/close?sessionId={sessionId}", token));

    public Task<List<MenuCategoryDto>> GetMenuAsync()
        => WithStaffAsync(token => api.GetAsync<List<MenuCategoryDto>>("api/staff/menu", token));

    public Task<MenuItemDto> CreateMenuItemAsync(CreateMenuItemRequest request)
        => WithStaffAsync(token => api.PostAsync<MenuItemDto>("api/staff/menu", request, token));

    public Task<MenuItemDto> UpdateMenuItemAsync(int id, UpdateMenuItemRequest request)
        => WithStaffAsync(token => api.PutAsync<MenuItemDto>($"api/staff/menu/{id}", request, token));

    public Task<MenuItemDto> UpdateAvailabilityAsync(int id, bool isAvailable, int version)
        => WithStaffAsync(token => api.PatchAsync<MenuItemDto>($"api/staff/menu/{id}/availability",
            new UpdateMenuItemAvailabilityRequest { IsAvailable = isAvailable, Version = version }, token));

    public Task DeleteMenuItemAsync(int id, int version)
        => WithStaffAsync(token => api.DeleteAsync($"api/staff/menu/{id}?version={version}", token));

    public Task<List<StaffOrderResponseDto>> GetOrdersAsync(string status)
    {
        var path = string.IsNullOrEmpty(status)
            ? "api/staff/orders"
            : $"api/staff/orders?status={Uri.EscapeDataString(status)}";
        return WithStaffAsync(token => api.GetAsync<List<StaffOrderResponseDto>>(path, token));
    }

    public Task<StaffOrderResponseDto> UpdateOrderStatusAsync(int id, string status, string? reason = null)
        => WithStaffAsync(token => api.PutAsync<StaffOrderResponseDto>($"api/staff/orders/{id}/status",
            new UpdateOrderStatusRequest { Status = status, RejectionReason = reason }, token));

    private async Task<T> WithStaffAsync<T>(Func<string, Task<T>> action)
    {
        var staff = session.Staff
            ?? throw new HttpRequestException("Először jelentkezz be.", null, HttpStatusCode.Unauthorized);
        try
        {
            return await action(staff.Token);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            if (session.Staff?.Token == staff.Token)
                session.Logout();
            throw;
        }
    }
}
