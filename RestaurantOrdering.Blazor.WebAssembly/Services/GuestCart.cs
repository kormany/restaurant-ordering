using RestaurantOrdering.Shared.DTOs.Guest;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public sealed class GuestCart
{
    public const int MaximumQuantity = 20;
    private readonly List<CartItem> _items = [];

    public IReadOnlyList<CartItem> Items => _items;
    public decimal Total => _items.Sum(item => item.Price * item.Quantity);
    private CreateOrderRequest? _pendingRequest;
    public bool HasPendingRequest => _pendingRequest is not null;
    public IEnumerable<CreateOrderItemRequest> PendingItems =>
        _pendingRequest?.Items?.OfType<CreateOrderItemRequest>() ?? Enumerable.Empty<CreateOrderItemRequest>();
    public bool IsLocked => IsSubmitting || HasPendingRequest;
    public bool CanSubmit => !IsSubmitting && (HasPendingRequest || (_items.Count > 0 && _items.All(item => item.IsAvailable)));
    public bool IsSubmitting { get; internal set; }

    public int QuantityOf(int menuItemId) => _items.Find(item => item.MenuItemId == menuItemId)?.Quantity ?? 0;

    public void Add(MenuItemDto menuItem)
    {
        if (IsLocked || !menuItem.IsAvailable)
            return;

        var item = _items.Find(item => item.MenuItemId == menuItem.Id);
        if (item is null)
            _items.Add(new CartItem(menuItem));
        else if (item.Quantity < MaximumQuantity && item.IsAvailable)
            item.Quantity++;
    }

    public void ChangeQuantity(CartItem item, int change)
    {
        if (IsLocked || !_items.Contains(item))
            return;

        var quantity = item.Quantity + change;
        if (quantity <= 0)
            _items.Remove(item);
        else if (quantity <= MaximumQuantity && (change < 0 || item.IsAvailable))
            item.Quantity = quantity;
    }

    public void Remove(CartItem item)
    {
        if (!IsLocked)
            _items.Remove(item);
    }

    public void Clear()
    {
        _items.Clear();
        _pendingRequest = null;
    }

    public void ReleaseRequest() => _pendingRequest = null;

    public void RestoreRequest(CreateOrderRequest request)
    {
        if (request.RequestId is not Guid id || id == Guid.Empty || request.Items is not { Count: > 0 })
            throw new ArgumentException("A pending request must contain an ID and items.", nameof(request));
        _pendingRequest = request;
    }

    public bool UpdateMenu(IEnumerable<MenuCategoryDto> menu)
    {
        var availableItems = menu.SelectMany(category => category.Items).ToDictionary(item => item.Id);
        var changed = false;
        foreach (var item in _items)
        {
            var available = availableItems.TryGetValue(item.MenuItemId, out var menuItem) && menuItem.IsAvailable;
            if (item.IsAvailable != available)
                changed = true;
            item.IsAvailable = available;
            if (menuItem is not null)
            {
                if (item.Price != menuItem.Price || item.Name != menuItem.Name)
                    changed = true;
                item.Price = menuItem.Price;
                item.Name = menuItem.Name;
            }
        }
        return changed;
    }

    public CreateOrderRequest CreateRequest() => _pendingRequest ??= new CreateOrderRequest
    {
        RequestId = Guid.NewGuid(),
        Items = _items.Select(item => (CreateOrderItemRequest?)new CreateOrderItemRequest
        {
            MenuItemId = item.MenuItemId,
            Quantity = item.Quantity,
            Note = string.IsNullOrWhiteSpace(item.Note) ? null : item.Note.Trim()
        }).ToList()
    };
}

public sealed class CartItem
{
    internal CartItem(MenuItemDto item)
    {
        MenuItemId = item.Id;
        Name = item.Name;
        Price = item.Price;
        IsAvailable = item.IsAvailable;
    }

    public int MenuItemId { get; }
    public string Name { get; internal set; }
    public decimal Price { get; internal set; }
    public int Quantity { get; internal set; } = 1;
    public string Note { get; set; } = string.Empty;
    public bool IsAvailable { get; internal set; }
}
