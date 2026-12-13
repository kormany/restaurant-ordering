using RestaurantOrdering.Blazor.WebAssembly.Services;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Tests.ClientTests;

public class GuestCartTests
{
    private static MenuItemDto Item => new() { Id = 1, Name = "Test item", Price = 1290, IsAvailable = true };

    [Fact]
    public void AddAndChangeQuantity_RespectMaximumAndRemoveAtZero()
    {
        var cart = new GuestCart();
        for (var i = 0; i < 25; i++) cart.Add(Item);
        var item = Assert.Single(cart.Items);
        Assert.Equal(20, item.Quantity);
        Assert.Equal(25800m, cart.Total);
        cart.ChangeQuantity(item, 1);
        Assert.Equal(20, item.Quantity);
        cart.ChangeQuantity(item, -20);
        Assert.Empty(cart.Items);
        Assert.False(cart.CanSubmit);
    }

    [Fact]
    public void MenuChanges_UpdatePriceAndDisableUnavailableItems()
    {
        var cart = new GuestCart();
        cart.Add(Item);
        var updated = Item;
        updated.Price = 1500;
        Assert.True(cart.UpdateMenu(new[] { new MenuCategoryDto { Items = new() { updated } } }));
        Assert.Equal(1500m, cart.Total);
        Assert.True(cart.CanSubmit);
        Assert.True(cart.UpdateMenu(Array.Empty<MenuCategoryDto>()));
        Assert.False(Assert.Single(cart.Items).IsAvailable);
        Assert.False(cart.CanSubmit);
    }

    [Fact]
    public void PendingRequest_RetainsIdentityAndPreventsCartEdits()
    {
        var cart = new GuestCart();
        cart.Add(Item);
        var original = Assert.Single(cart.Items);
        original.Note = " Test note ";
        var request = cart.CreateRequest();
        Assert.NotNull(request.RequestId);
        Assert.True(cart.HasPendingRequest);
        cart.Add(Item);
        cart.Remove(original);
        cart.ChangeQuantity(original, 1);
        Assert.Equal(1, Assert.Single(cart.Items).Quantity);
        Assert.True(cart.UpdateMenu(Array.Empty<MenuCategoryDto>()));
        Assert.True(cart.CanSubmit);
        var retry = cart.CreateRequest();
        Assert.Equal(request.RequestId, retry.RequestId);
        Assert.NotNull(retry.Items);
        Assert.Equal("Test note", Assert.Single(retry.Items)!.Note);
        cart.Clear();
        Assert.False(cart.HasPendingRequest);
        Assert.Empty(cart.Items);
    }

    [Fact]
    public void RestoredPendingRequest_RetainsIdentityAndPayloadWithoutAnEditableCart()
    {
        var original = new GuestCart();
        original.Add(Item);
        Assert.Single(original.Items).Note = "No onions";
        var request = original.CreateRequest();
        var serialized = System.Text.Json.JsonSerializer.Serialize(request);
        var restored = System.Text.Json.JsonSerializer.Deserialize<CreateOrderRequest>(serialized);
        Assert.NotNull(restored);
        var cart = new GuestCart();
        cart.RestoreRequest(restored);
        Assert.True(cart.CanSubmit);
        Assert.True(cart.IsLocked);
        cart.Add(Item);
        Assert.Empty(cart.Items);
        var retry = cart.CreateRequest();
        Assert.Equal(request.RequestId, retry.RequestId);
        Assert.NotNull(retry.Items);
        var item = Assert.Single(retry.Items);
        Assert.NotNull(item);
        Assert.Equal(1, item.MenuItemId);
        Assert.Equal(1, item.Quantity);
        Assert.Equal("No onions", item.Note);
    }

    [Fact]
    public void SessionChangeAndExpiration_ClearOnlyTheRelevantState()
    {
        var state = new SessionState();
        state.SetStaff(new StaffLoginResponse { Token = "staff", ExpiresAt = DateTime.UtcNow.AddHours(1) });
        var guest = new GuestSessionJoinResponse { Token = "guest1", ExpiresAt = DateTime.UtcNow.AddHours(1) };
        state.SetGuest(guest);
        state.Cart.Add(Item);
        var oldCart = state.Cart;
        state.SetGuest(new GuestSessionJoinResponse { Token = "guest2", ExpiresAt = DateTime.UtcNow.AddHours(1) });
        Assert.NotSame(oldCart, state.Cart);
        Assert.Empty(state.Cart.Items);
        var expired = new GuestSessionJoinResponse { Token = "expired", ExpiresAt = DateTime.UtcNow.AddMinutes(-1) };
        state.SetGuest(expired);
        state.Cart.Add(Item);
        var expiredSessions = state.ExpireSessions();
        Assert.True(expiredSessions.GuestExpired);
        Assert.False(expiredSessions.StaffExpired);
        Assert.Null(state.Guest);
        Assert.Empty(state.Cart.Items);
        Assert.NotNull(state.Staff);
    }

    [Fact]
    public void DisplayTime_TreatsUnspecifiedDatabaseTimeAsUtc()
    {
        var time = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Unspecified);
        var utc = DisplayTime.AsUtc(time);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(time.Ticks, utc.Ticks);
    }
}
