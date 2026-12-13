using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

// Guest and staff sessions are independent within a browser tab.
public class SessionState
{
    private GuestSessionJoinResponse? _guest;
    private StaffLoginResponse? _staff;

    public GuestSessionJoinResponse? Guest => _guest is not null && _guest.ExpiresAt > DateTime.UtcNow
        ? _guest : null;

    public StaffLoginResponse? Staff => _staff is not null && _staff.ExpiresAt > DateTime.UtcNow
        ? _staff : null;

    public void SetGuest(GuestSessionJoinResponse guest) => _guest = guest;
    public void SetStaff(StaffLoginResponse staff) => _staff = staff;
    public void LeaveTable() => _guest = null;
    public void Logout() => _staff = null;
}
