namespace RestaurantOrdering.DataAccess.Models;

// A separate active token is stored for each staff login.
public class StaffToken
{
    public Guid Id { get; set; }
    public DateTime ExpiresAt { get; set; }
}
