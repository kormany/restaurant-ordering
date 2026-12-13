namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public static class DisplayTime
{
    public static DateTime AsUtc(DateTime time) => time.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time.ToUniversalTime();

    public static string Local(DateTime time) => AsUtc(time).ToLocalTime().ToString("yyyy. MM. dd. HH:mm");
}
