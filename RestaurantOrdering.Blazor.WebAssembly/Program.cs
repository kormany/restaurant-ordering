using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RestaurantOrdering.Blazor.WebAssembly;
using RestaurantOrdering.Blazor.WebAssembly.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("API base URL is not configured.");
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(new Uri(builder.HostEnvironment.BaseAddress), apiBaseUrl),
    Timeout = TimeSpan.FromSeconds(30)
});
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<SessionState>();
builder.Services.AddScoped<PendingOrderStorage>();
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped<GuestService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<RealtimeService>();

await builder.Build().RunAsync();
