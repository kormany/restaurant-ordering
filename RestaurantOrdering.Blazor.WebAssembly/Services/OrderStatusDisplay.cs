namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public static class OrderStatusDisplay
{
    public static string Label(string status) => status switch
    {
        "Submitted" => "Leadott",
        "Accepted" => "Elfogadott",
        "Prepared" => "Elkészült",
        "Served" => "Felszolgált",
        "Rejected" => "Elutasított",
        _ => status
    };

    public static string CssClass(string status) => status switch
    {
        "Submitted" => "bg-secondary",
        "Accepted" => "bg-primary",
        "Prepared" => "bg-warning text-dark",
        "Served" => "bg-success",
        "Rejected" => "bg-danger",
        _ => "bg-secondary"
    };
}
