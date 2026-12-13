using RestaurantOrdering.Shared.Enums;
using System.Net;
using RestaurantOrdering.Blazor.WebAssembly.Services;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.Shared.DTOs.Staff;

namespace RestaurantOrdering.Blazor.WebAssembly.Pages.Staff;

public partial class StaffHome
{
    private enum StaffView { Orders, Tables, Menu }

    private StaffView _view = StaffView.Orders;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string? _error;
    private string? _success;
    private bool _busy;
    private bool _refreshing;
    private bool ActionsDisabled => _busy || _refreshing;
    private bool _refreshPending;
    private string? _refreshError;
    private bool _disposed;
    private bool _loaded;
    private string _statusFilter = string.Empty;
    private List<StaffOrderResponseDto> _orders = [];
    private List<RestaurantTableDto> _tables = [];
    private List<MenuCategoryDto> _menu = [];
    private string _tableName = string.Empty;
    private int? _closeTableId;
    private int? _closeSessionId;
    private int? _rejectOrderId;
    private string _rejectionReason = string.Empty;
    private int? _deleteItemId;
    private int? _deleteVersion;
    private bool _includeClosedSessions;
    private MenuItemEditor? _editItem;

    protected override async Task OnInitializedAsync()
    {
        Realtime.StaffChanged += OnStaffChanged;
        Realtime.StateChanged += OnRealtimeTick;
        if (Session.Staff is not null)
            await RefreshAsync();
    }

    private async Task LoginAsync()
    {
        if (ActionsDisabled) return;
        ResetView();
        try
        {
            await RunAsync(async () =>
            {
                await Authentication.LoginAsync(_email, _password);
                await LoadAsync();
            });
        }
        finally { _password = string.Empty; }
    }

    private async Task LogoutAsync()
    {
        if (ActionsDisabled) return;
        _busy = true;
        ResetView();
        ClearMessages();
        _password = string.Empty;
        try { await Authentication.LogoutAsync(); }
        catch (HttpRequestException exception)
        {
            _error = "Helyben kijelentkeztél, de a szerver nem erősítette meg a token visszavonását. " + exception.Message;
        }
        finally { _busy = false; }
    }

    private void ResetView()
    {
        _view = StaffView.Orders;
        _statusFilter = string.Empty;
        _includeClosedSessions = false;
        _loaded = false;
        _refreshPending = false;
        _refreshError = null;
        _orders = [];
        _tables = [];
        _menu = [];
        _tableName = string.Empty;
        _editItem = null;
        ClearConfirmations();
    }

    private void ClearMessages()
    {
        _error = null;
        _success = null;
    }

    private void ClearConfirmations()
    {
        CancelClose();
        CancelDelete();
        CancelRejection();
    }

    private async Task SwitchViewAsync(StaffView view)
    {
        if (ActionsDisabled || _view == view) return;
        _view = view;
        _loaded = false;
        _editItem = null;
        ClearConfirmations();
        await RefreshAsync();
    }

    private async Task FilterChangedAsync(Microsoft.AspNetCore.Components.ChangeEventArgs args)
    {
        if (ActionsDisabled) return;
        _statusFilter = args.Value?.ToString() ?? string.Empty;
        _loaded = false;
        CancelRejection();
        await RefreshAsync();
    }

    private Task RefreshAsync()
    {
        ClearConfirmations();
        return RunAsync(LoadAsync);
    }

    private async Task LoadAsync()
    {
        switch (_view)
        {
            case StaffView.Orders:
                _orders = await StaffApi.GetOrdersAsync(_statusFilter);
                break;
            case StaffView.Tables:
                _tables = await StaffApi.GetTablesAsync();
                break;
            case StaffView.Menu:
                _menu = await StaffApi.GetMenuAsync();
                break;
        }
        if (_closeTableId is { } tableId && !_tables.Any(table => table.Id == tableId && table.CurrentSessionId == _closeSessionId))
            CancelClose();
        if (_deleteItemId is { } itemId && !_menu.SelectMany(category => category.Items).Any(item => item.Id == itemId && item.Version == _deleteVersion))
            CancelDelete();
        _loaded = true;
        _refreshError = null;
    }

    private async Task RunAsync(Func<Task> action, string? conflictMessage = null)
    {
        if (ActionsDisabled) return;
        _busy = true;
        ClearMessages();
        try { await action(); }
        catch (HttpRequestException exception)
        {
            if (Session.Staff is null)
                ResetView();
            if (Session.Staff is not null) _refreshPending = true;
            if (_success is not null)
                _error = "A módosítás sikerült, de az adatok frissítése nem. " + exception.Message;
            else if (exception.StatusCode == HttpStatusCode.Conflict && conflictMessage is not null)
            {
                _error = exception.Message == "A művelet a jelenlegi állapotban nem hajtható végre."
                    ? conflictMessage : exception.Message;
                ClearConfirmations();
                CancelItemEdit();
                try { await LoadAsync(); }
                catch (HttpRequestException refreshException)
                {
                    _error += " " + refreshException.Message;
                    if (Session.Staff is null) ResetView();
                    else _refreshPending = true;
                }
            }
            else
            {
                _error = exception.Message;
                // Do not keep actionable stale data after a failed or uncertain write.
                if (conflictMessage is not null &&
                    (exception.StatusCode is null || exception.StatusCode == HttpStatusCode.NotFound ||
                     (int)exception.StatusCode.Value >= 500))
                    { _loaded = false; _refreshPending = true; }
            }
        }
        finally { _busy = false; await RefreshFromSignalRAsync(); }
    }

    private void OnStaffChanged(RealtimeChange change)
    {
        if (_disposed) return;
        _ = InvokeAsync(async () =>
        {
            if (Session.Staff is not null && !AffectsCurrentView(change)) return;
            _refreshPending = true;
            await RefreshFromSignalRAsync();
            if (!_disposed) StateHasChanged();
        });
    }

    private bool AffectsCurrentView(RealtimeChange change) => change switch
    {
        RealtimeChange.Orders => _view is StaffView.Orders or StaffView.Tables,
        RealtimeChange.Tables => _view is StaffView.Orders or StaffView.Tables,
        RealtimeChange.Menu => _view == StaffView.Menu,
        RealtimeChange.WaiterCalls => false,
        _ => true
    };

    private void OnRealtimeTick()
    {
        if (!_disposed && (_refreshPending || (Session.Staff is null && _loaded)))
            OnStaffChanged(RealtimeChange.All);
    }

    private async Task RefreshFromSignalRAsync()
    {
        if (ActionsDisabled || _disposed || !_refreshPending) return;
        _refreshing = true;
        StateHasChanged();
        try
        {
            while (_refreshPending && !_disposed)
            {
                _refreshPending = false;
                if (Session.Staff is null)
                {
                    ResetView();
                    break;
                }
                try
                {
                    await LoadAsync();
                    if (_rejectOrderId is { } id && !_orders.Any(order => order.Id == id && order.Status == nameof(OrderStatus.Submitted)))
                        CancelRejection();
                }
                catch (HttpRequestException exception)
                {
                    _refreshError = exception.Message;
                    if (Session.Staff is null) ResetView();
                    else _refreshPending = true;
                    break;
                }
            }
        }
        finally { _refreshing = false; }
    }

    public void Dispose()
    {
        _disposed = true;
        Realtime.StaffChanged -= OnStaffChanged;
        Realtime.StateChanged -= OnRealtimeTick;
    }

    private Task ChangeStatusAsync(int id, string status, string? reason = null)
        => RunAsync(async () =>
        {
            var order = await StaffApi.UpdateOrderStatusAsync(id, status, reason);
            CancelRejection();
            _success = $"A(z) #{id} rendelés új állapota: {OrderStatusDisplay.Label(order.Status)}.";
            await LoadAsync();
        }, "A rendelés állapota időközben megváltozott. Ellenőrizd a frissített listát.");

    private void BeginRejection(int id)
    {
        ClearMessages();
        _rejectOrderId = id;
        _rejectionReason = string.Empty;
    }

    private void CancelRejection()
    {
        _rejectOrderId = null;
        _rejectionReason = string.Empty;
    }

    private Task RejectAsync(int id)
    {
        if (ActionsDisabled || _rejectOrderId != id) return Task.CompletedTask;
        if (string.IsNullOrWhiteSpace(_rejectionReason) || _rejectionReason.Length > 500)
        {
            ClearMessages();
            _error = "Adj meg egy legfeljebb 500 karakteres indoklást.";
            return Task.CompletedTask;
        }
        return ChangeStatusAsync(id, nameof(OrderStatus.Rejected), _rejectionReason.Trim());
    }

    private Task CreateTableAsync()
    {
        if (ActionsDisabled) return Task.CompletedTask;
        if (string.IsNullOrWhiteSpace(_tableName) || _tableName.Length > 50)
        {
            ClearMessages();
            _error = "Adj meg egy legfeljebb 50 karakteres asztalnevet.";
            return Task.CompletedTask;
        }
        return RunAsync(async () =>
        {
            var table = await StaffApi.CreateTableAsync(_tableName.Trim());
            _tableName = string.Empty;
            _success = $"A(z) {table.Name} asztal létrejött. Kód: {table.AccessCode}.";
            await LoadAsync();
        }, "Már létezik ilyen nevű asztal, vagy az asztal nem hozható létre.");
    }

    private Task OpenTableAsync(int id)
        => RunAsync(async () =>
        {
            var table = await StaffApi.OpenTableAsync(id);
            _success = $"A(z) {table.TableName} asztal megnyitva.";
            await LoadAsync();
        }, "Az asztal már nyitva van, vagy az állapota időközben megváltozott.");

    private void BeginClose(RestaurantTableDto table)
    {
        ClearMessages();
        _closeTableId = table.Id;
        _closeSessionId = table.CurrentSessionId;
    }

    private void CancelClose()
    {
        _closeTableId = null;
        _closeSessionId = null;
    }

    private Task CloseTableAsync(int id)
    {
        if (_closeTableId != id || _closeSessionId is not { } sessionId) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await StaffApi.CloseTableAsync(id, sessionId);
            CancelClose();
            _success = "Az asztal lezárva.";
            await LoadAsync();
        }, "Az asztal nem zárható le: még van befejezetlen rendelés, vagy már lezárták.");
    }

    private void BeginCreateItem()
    {
        if (_menu.Count == 0) return;
        ClearMessages();
        CancelDelete();
        _editItem = new MenuItemEditor { CategoryId = _menu[0].Id };
    }

    private void BeginEditItem(int categoryId, MenuItemDto item)
    {
        ClearMessages();
        CancelDelete();
        _editItem = new MenuItemEditor
        {
            Id = item.Id,
            CategoryId = categoryId,
            Name = item.Name,
            Description = item.Description,
            Price = (int)item.Price,
            Version = item.Version,
            Allergens = item.Allergens,
            Tags = item.Tags,
            IsAvailable = item.IsAvailable
        };
    }

    private void CancelItemEdit() => _editItem = null;

    private Task SaveItemAsync()
    {
        if (ActionsDisabled || _editItem is not { } edit) return Task.CompletedTask;
        if (string.IsNullOrWhiteSpace(edit.Name) || edit.Name.Length > 150 ||
            edit.Description.Length > 1000 || edit.Price < 1 ||
            !_menu.Any(category => category.Id == edit.CategoryId))
        {
            ClearMessages();
            _error = "Ellenőrizd a nevet, a leírást, a kategóriát és a pozitív egész árat.";
            return Task.CompletedTask;
        }
        return RunAsync(async () =>
        {
            if (edit.Id is { } id)
            {
                await StaffApi.UpdateMenuItemAsync(id, new UpdateMenuItemRequest
                {
                    Name = edit.Name.Trim(), Description = edit.Description.Trim(),
                    MenuCategoryId = edit.CategoryId, Price = edit.Price, Allergens = edit.Allergens, Tags = edit.Tags, IsAvailable = edit.IsAvailable, Version = edit.Version
                });
                _success = "Az ételtétel módosítva.";
            }
            else
            {
                await StaffApi.CreateMenuItemAsync(new CreateMenuItemRequest
                {
                    Name = edit.Name.Trim(), Description = edit.Description.Trim(),
                    MenuCategoryId = edit.CategoryId, Price = edit.Price, Allergens = edit.Allergens, Tags = edit.Tags
                });
                _success = "Az új ételtétel létrejött.";
            }
            CancelItemEdit();
            await LoadAsync();
        }, "Az étlap időközben megváltozott. Ellenőrizd a frissített adatokat.");
    }

    private Task ToggleAvailabilityAsync(MenuItemDto item)
        => RunAsync(async () =>
        {
            var updated = await StaffApi.UpdateAvailabilityAsync(item.Id, !item.IsAvailable, item.Version);
            if (_editItem?.Id == updated.Id) CancelItemEdit();
            _success = updated.IsAvailable ? "Az ételtétel rendelhető." : "Az ételtétel nem rendelhető.";
            await LoadAsync();
        }, "Az ételtétel állapota időközben megváltozott.");

    private void BeginDelete(MenuItemDto item)
    {
        ClearMessages();
        CancelItemEdit();
        _deleteItemId = item.Id;
        _deleteVersion = item.Version;
    }

    private void CancelDelete()
    {
        _deleteItemId = null;
        _deleteVersion = null;
    }

    private Task DeleteItemAsync(int id)
    {
        if (_deleteItemId != id || _deleteVersion is not { } version) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await StaffApi.DeleteMenuItemAsync(id, version);
            CancelDelete();
            _success = "Az ételtétel törölve.";
            await LoadAsync();
        }, "Az ételtétel nem törölhető, vagy már törölték.");
    }

    private string ViewClass(StaffView view) => _view == view ? "btn btn-primary" : "btn btn-outline-primary";
    private static string Money(decimal amount) => $"{amount:0} Ft";
    private static string LocalTime(DateTime time) => DisplayTime.Local(time);
    private IEnumerable<StaffOrderResponseDto> VisibleOrders => _orders.Where(order => _includeClosedSessions || order.IsSessionOpen);

    private sealed class MenuItemEditor
    {
        public int? Id { get; set; }
        public int Version { get; set; }
        public int CategoryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Price { get; set; } = 1;
        public int Allergens { get; set; }
        public int Tags { get; set; }
        public bool IsAvailable { get; set; } = true;
    }
}
