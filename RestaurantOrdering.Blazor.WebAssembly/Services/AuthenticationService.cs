using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class AuthenticationService(ApiClient api, SessionState session)
{
    public async Task JoinAsync(string accessCode)
    {
        var guest = await api.PostAsync<GuestSessionJoinResponse>("api/guest/sessions/join",
            new GuestSessionJoinRequest { AccessCode = accessCode.Trim() });
        session.SetGuest(guest);
    }

    public async Task LoginAsync(string email, string password)
    {
        var staff = await api.PostAsync<StaffLoginResponse>("api/Auth/login",
            new StaffLoginRequest { Email = email.Trim(), Password = password });
        session.SetStaff(staff);
    }

    public void LeaveTable() => session.LeaveTable();
    public async Task LogoutAsync()
    {
        var staff = session.Staff;
        session.Logout();
        if (staff is not null)
        {
            try { await api.PostNoContentAsync("api/Auth/logout", staff.Token); }
            catch (HttpRequestException exception) when (exception.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                // The token is already expired or revoked.
                return;
            }
        }
    }
}
