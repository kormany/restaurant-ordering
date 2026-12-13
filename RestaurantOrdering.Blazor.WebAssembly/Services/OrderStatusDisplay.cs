using RestaurantOrdering.Shared.Enums;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public static class OrderStatusDisplay
{
    public static string Label(string status) => status switch
    {
        nameof(OrderStatus.Submitted) => "Leadott",
        nameof(OrderStatus.Accepted) => "Elfogadott",
        nameof(OrderStatus.Prepared) => "Elkészült",
        nameof(OrderStatus.Served) => "Felszolgált",
        nameof(OrderStatus.Rejected) => "Elutasított",
        _ => status
    };

    public static string CssClass(string status) => status switch
    {
        nameof(OrderStatus.Submitted) => "bg-secondary",
        nameof(OrderStatus.Accepted) => "bg-primary",
        nameof(OrderStatus.Prepared) => "bg-warning text-dark",
        nameof(OrderStatus.Served) => "bg-success",
        nameof(OrderStatus.Rejected) => "bg-danger",
        _ => "bg-secondary"
    };
}
