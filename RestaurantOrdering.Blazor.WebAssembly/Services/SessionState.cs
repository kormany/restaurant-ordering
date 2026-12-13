using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

// Guest and staff sessions are independent within a browser tab.
public class SessionState
{
    private GuestSessionJoinResponse? _guest;
    private StaffLoginResponse? _staff;

    public GuestSessionJoinResponse? Guest => _guest is not null && DisplayTime.AsUtc(_guest.ExpiresAt) > DateTime.UtcNow
        ? _guest : null;

    public StaffLoginResponse? Staff => _staff is not null && DisplayTime.AsUtc(_staff.ExpiresAt) > DateTime.UtcNow
        ? _staff : null;

    public GuestCart Cart { get; private set; } = new();

    public (bool GuestExpired, bool StaffExpired) ExpireSessions()
    {
        var guestExpired = _guest is not null && Guest is null;
        var staffExpired = _staff is not null && Staff is null;
        if (guestExpired) LeaveTable();
        if (staffExpired) Logout();
        return (guestExpired, staffExpired);
    }

    public void SetGuest(GuestSessionJoinResponse guest)
    {
        Cart = new GuestCart();
        _guest = guest;
    }
    public void SetStaff(StaffLoginResponse staff) => _staff = staff;
    public void LeaveTable()
    {
        _guest = null;
        Cart = new GuestCart();
    }
    public void Logout() => _staff = null;
}
