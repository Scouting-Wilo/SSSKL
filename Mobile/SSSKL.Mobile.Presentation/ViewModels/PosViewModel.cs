using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Popups;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// Native point of sale for a member's own phone: pick products and people (yourself preselected),
/// an amount and optionally split the cost. Same rules as Frontend features/pos. On a kiosk account (a shared
/// tablet at the bar) it clears the selection for the next person after a minute without a touch, and shows the
/// live display as a screensaver after two (<see cref="Activate"/>, <see cref="NoteActivity"/>).
/// Without a connection it keeps working: it shows the data it loaded last (<see cref="PosSnapshot"/>) and puts orders
/// that can't be sent in Core's <see cref="OrderQueue"/>, which sends them when the connection returns.
/// </summary>
public sealed partial class PosViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    AchievementPopupCoordinator achievements,
    IUserDialogs dialogs,
    IHaptics haptics,
    AppEndpoints endpoints,
    TimeProvider time,
    IAppNavigator navigator,
    OrderQueue queue,
    IOfflineOrderStore offlineStore,
    INetworkStatus network,
    ILogger<PosViewModel> logger) : ObservableObject
{
    /// <summary>On a kiosk account, the selection is cleared after this long without a touch.</summary>
    public static readonly TimeSpan KioskResetAfter = TimeSpan.FromSeconds(60);

    /// <summary>On a kiosk account, the live display takes over as a screensaver after this long without a touch.</summary>
    public static readonly TimeSpan KioskScreensaverAfter = TimeSpan.FromMinutes(2);

    /// <summary>How long the "order placed" confirmation stays in the pay panel.</summary>
    public static readonly TimeSpan OrderPlacedDuration = TimeSpan.FromSeconds(3);

    /// <summary>How long it stays when the order can be undone from it.</summary>
    public static readonly TimeSpan UndoDuration = TimeSpan.FromSeconds(10);

    /// <summary>The undo button goes this long before the API stops accepting it, for slow connections.</summary>
    public static readonly TimeSpan UndoSafetyMargin = TimeSpan.FromSeconds(15);

    public const int MinAmount = 1;
    public const int MaxAmount = 99;
    public const int UserSearchThreshold = 6;

    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");
    private List<UserItemViewModel> _allUsers = [];
    private IReadOnlyList<Guid> _undoOrderIds = [];
    private CancellationTokenSource? _orderPlacedTimer;
    private CancellationTokenSource? _idleTimer;
    /// <summary>The page is on screen (between <see cref="Activate"/> and <see cref="Deactivate"/>).</summary>
    private bool _active;
    /// <summary>Set while the idle reset clears the form, so its own changes don't count as a touch.</summary>
    private bool _resettingForIdle;

    /// <summary>Raised after the idle reset cleared the form, so the page can scroll back to the top.</summary>
    public event EventHandler? ResetForNextPerson;

    /// <summary>The queue indicator was tapped: the page shows the queue sheet.</summary>
    public event EventHandler? QueueRequested;

    /// <summary>
    /// The connection came back while Kassa shows its last loaded data: the page reloads (on the main thread). May be
    /// raised on any thread.
    /// </summary>
    public event EventHandler? ConnectionRestored;

    /// <summary>The signed-in user of the snapshot in use while offline (the API couldn't tell who it is).</summary>
    private CurrentUser? _offlineUser;
    /// <summary>When the products and people on screen were loaded.</summary>
    private DateTimeOffset? _dataLoadedAt;
    private bool _subscribed;

    /// <summary>The signed-in user: from the API, or from the last snapshot while offline.</summary>
    private CurrentUser? Me => currentUser.User ?? _offlineUser;

    /// <summary>Every product, in category order with your frequent products first.</summary>
    public ObservableCollection<ProductItemViewModel> Products { get; } = [];

    /// <summary>The products of the active category chip (all of them under "Alles"), in the order of <see cref="Products"/>.</summary>
    public ObservableCollection<ProductItemViewModel> VisibleProducts { get; } = [];

    /// <summary>"Alles", the categories that have products in the admin's order, and "Overig"; empty without categories.</summary>
    public ObservableCollection<CategoryChipViewModel> Categories { get; } = [];

    /// <summary>The chip bar shows when the products fall in more than one group.</summary>
    [ObservableProperty]
    public partial bool ShowCategories { get; set; }
    public ObservableCollection<UserItemViewModel> VisibleUsers { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit), nameof(ShowSkeleton))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeleton))]
    public partial bool HasLoaded { get; set; }

    /// <summary>The first load failed: the page shows its error state with a retry button.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeleton))]
    public partial bool HasLoadError { get; set; }

    /// <summary>Placeholder tiles while the first load runs (not while refreshing).</summary>
    public bool ShowSkeleton => IsLoading && !HasLoaded && !HasLoadError;

    /// <summary>The pay panel shows the confirmation of the order just placed (for a few seconds).</summary>
    [ObservableProperty]
    public partial bool ShowOrderPlaced { get; set; }

    /// <summary>"Order geplaatst!", or "In de wachtrij" for an order that waits for a connection.</summary>
    [ObservableProperty]
    public partial string OrderPlacedTitle { get; set; } = Texts.OrderPlaced;

    /// <summary>The confirmation is for an order that went into the queue.</summary>
    [ObservableProperty]
    public partial bool IsOrderQueued { get; set; }

    /// <summary>What was ordered, e.g. "2× Bier · € 5,00".</summary>
    [ObservableProperty]
    public partial string? OrderPlacedDetail { get; set; }

    /// <summary>Your saldo after the order; null when it couldn't be refreshed or you didn't order for yourself.</summary>
    [ObservableProperty]
    public partial string? OrderPlacedSaldo { get; set; }

    /// <summary>The confirmation offers "Ongedaan maken" for the order just placed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool CanUndo { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool IsUndoing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool IsSubmitting { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial bool ShowUserSearch { get; set; }

    [ObservableProperty]
    public partial string UserQuery { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(SummaryText), nameof(CanSubmit))]
    [NotifyCanExecuteChangedFor(nameof(DecreaseAmountCommand), nameof(IncreaseAmountCommand))]
    public partial int Amount { get; set; } = MinAmount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(SummaryText))]
    public partial bool Split { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSplit), nameof(Summary), nameof(SummaryText), nameof(CanSubmit))]
    public partial int SelectedUserCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(SummaryText), nameof(CanSubmit), nameof(HasProductAmounts), nameof(ShowsSingleAmount))]
    public partial int SelectedProductCount { get; set; }

    /// <summary>The selected products in the order they were picked; with more than one, each has its own amount.</summary>
    public ObservableCollection<ProductItemViewModel> SelectedProducts { get; } = [];

    /// <summary>More than one product: the pay panel shows an amount per product instead of the single stepper.</summary>
    public bool HasProductAmounts => SelectedProductCount > 1;

    public bool ShowsSingleAmount => !HasProductAmounts;

    public bool IsGuest => Me?.IsInRole(RoleNames.Guest) ?? false;

    /// <summary>A review account: it sees the POS but the API refuses its orders.</summary>
    public bool IsReadOnly => Me?.ReadOnly ?? false;

    /// <summary>Guests and review accounts can't order; the notice says why.</summary>
    public bool CannotOrder => IsGuest || IsReadOnly;

    public string CannotOrderText => IsReadOnly ? Texts.ReadOnlyCannotOrder : Texts.GuestCannotOrder;

    /// <summary>
    /// The account waits for an admin's approval: the API refuses it the POS data, so the page shows a notice
    /// instead of loading.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    public partial bool IsMembershipPending { get; set; }

    /// <summary>A shared kiosk account: nobody is preselected and the idle reset and screensaver run.</summary>
    public bool IsKiosk => Me?.IsInRole(RoleNames.Kiosk) ?? false;

    /// <summary>Kassa shows the data it loaded last, because the API can't be reached.</summary>
    [ObservableProperty]
    public partial bool IsOffline { get; set; }

    /// <summary>"Offline: laatst bijgewerkt 14:32".</summary>
    [ObservableProperty]
    public partial string? OfflineText { get; set; }

    /// <summary>There are queued orders (waiting, too old or failed): the indicator shows.</summary>
    [ObservableProperty]
    public partial bool HasQueue { get; set; }

    /// <summary>The indicator, e.g. "3 bestellingen wachten op verbinding" or "1 bestelling mislukt".</summary>
    [ObservableProperty]
    public partial string? QueueText { get; set; }

    /// <summary>Some queued orders were refused or are too old: they need someone to look at them.</summary>
    [ObservableProperty]
    public partial bool QueueNeedsAttention { get; set; }

    /// <summary>The queue sheet's rows, oldest first. Replaced as a whole on every change.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QueuedOrderItemViewModel> QueueItems { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendQueueNowCommand))]
    public partial bool IsQueueSending { get; set; }

    /// <summary>The API wants a new sign-in before the queue can be sent.</summary>
    [ObservableProperty]
    public partial bool IsQueueWaitingForSignIn { get; set; }

    public bool CanSplit => SelectedUserCount > 1;

    public OrderSummary? Summary => HasProductAmounts
        ? OrderPricing.Calculate(SelectedProducts.Select(p => (p.Price, p.Quantity)), SelectedUserCount, Split)
        : OrderPricing.Calculate(Products.Where(p => p.IsSelected).Select(p => p.Price), SelectedUserCount, Amount, Split);

    public string SummaryText
    {
        get
        {
            var summary = Summary;
            if (summary is null)
            {
                return Texts.PosSelectHint;
            }
            var total = $"{Texts.Total} {summary.Total.ToString("C", Dutch)}";
            return SelectedUserCount > 1 ? $"{total}, {summary.PerUser.ToString("C", Dutch)} {Texts.PerPerson}" : total;
        }
    }

    public bool CanSubmit => !IsLoading && !IsSubmitting && !CannotOrder && !IsMembershipPending && Summary is not null;

    [RelayCommand]
    public async Task LoadAsync()
    {
        HasLoadError = false;
        IsLoading = true;
        try
        {
            // A pending account (or one not loaded yet) is checked first: the API refuses pending accounts the
            // POS data, so they get the notice without further calls.
            var userRefreshed = false;
            if (currentUser.User is null || currentUser.IsMembershipPending)
            {
                await (currentUser.User is null ? currentUser.RefreshAsync(CancellationToken.None) : RefreshUserQuietlyAsync());
                userRefreshed = true;
            }
            IsMembershipPending = currentUser.IsMembershipPending;
            if (IsMembershipPending)
            {
                ClearProducts();
                Categories.Clear();
                ShowCategories = false;
                ApplyCategoryFilter();
                _allUsers = [];
                ApplyUserFilter();
                HasLoaded = true;
                return;
            }

            // The saldo can have changed elsewhere, so refresh a cached user too (quietly: it's still usable).
            Task userTask = userRefreshed ? Task.CompletedTask : RefreshUserQuietlyAsync();
            var orderTask = api.GetOrderInitializeAsync(CancellationToken.None);
            // Await both together: if one fails, the other's exception is still observed (no UnobservedTaskException).
            await Task.WhenAll(userTask, orderTask);
            var data = await orderTask;
            _offlineUser = null;
            ApplyData(data, time.GetUtcNow());
            if (currentUser.User is { } me)
            {
                await SaveSnapshotAsync(new PosSnapshot(me, data, time.GetUtcNow()));
            }
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Loading POS data failed");
            if (OrderQueue.IsConnectionFailure(ex) && !HasLoaded && await LoadSnapshotAsync() is { } snapshot)
            {
                // No connection and nothing on screen yet: the data loaded last, so orders can go into the queue.
                _offlineUser = currentUser.User is null ? snapshot.User : null;
                ApplyData(snapshot.Data, snapshot.SavedAt);
                ShowOffline();
            }
            else
            {
                if (OrderQueue.IsConnectionFailure(ex) && HasLoaded)
                {
                    ShowOffline();
                }
                HasLoadError = await LoadFailure.ReportAsync(dialogs, haptics, HasLoaded);
            }
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }

        if (Me is { } user)
        {
            await queue.UseUserAsync(user.Id);
        }
        SyncQueue();
    }

    /// <summary>Shows products and people (from the API, or the snapshot while offline).</summary>
    private void ApplyData(OrderInitialize data, DateTimeOffset loadedAt)
    {
        var me = Me?.Id;
        var categories = data.Categories.OrderBy(c => c.SortOrder).ToList();
        ClearProducts();
        foreach (var product in FrequentFirst(OrderByCategory(data.Products, categories).ToList(), data.FrequentProductIds))
        {
            var item = new ProductItemViewModel(product, data.FrequentProductIds.Contains(product.Id),
                string.IsNullOrEmpty(product.ImageUrl) ? null : endpoints.ResolveApiUrl(product.ImageUrl),
                CategoryKeyOf(product, categories));
            item.PropertyChanged += OnProductQuantityChanged;
            Products.Add(item);
        }
        BuildCategories(categories);

        // You come first: on a phone you mostly order for yourself.
        _allUsers = data.Users
            .Select(u => new UserItemViewModel(u.Id, u.FullName, endpoints.ResolveApiUrl(u.ProfilePictureUrl), u.Id == me))
            .OrderByDescending(u => u.IsSelf)
            .ToList();
        ShowUserSearch = _allUsers.Count > UserSearchThreshold;
        ApplySaldo();
        ResetSelection();
        OnPropertyChanged(nameof(IsGuest));
        OnPropertyChanged(nameof(IsReadOnly));
        OnPropertyChanged(nameof(CannotOrder));
        OnPropertyChanged(nameof(CannotOrderText));
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(IsKiosk));
        _dataLoadedAt = loadedAt;
        IsOffline = false;
        OfflineText = null;
        HasLoaded = true;
        NoteActivity();
    }

    private void ShowOffline()
    {
        IsOffline = true;
        OfflineText = _dataLoadedAt is { } at ? Texts.OfflineSince(Display.ToLocal(at.UtcDateTime).ToString("HH:mm", Display.Dutch)) : null;
    }

    private async Task<PosSnapshot?> LoadSnapshotAsync()
    {
        try
        {
            var snapshot = await offlineStore.LoadSnapshotAsync();
            // Only your own: a snapshot of someone else (who didn't sign out) is never shown.
            return snapshot is not null && (currentUser.User is null || snapshot.User.Id == currentUser.User.Id) ? snapshot : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Reading the POS snapshot failed");
            return null;
        }
    }

    private async Task SaveSnapshotAsync(PosSnapshot snapshot)
    {
        try
        {
            await offlineStore.SaveSnapshotAsync(snapshot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Saving the POS snapshot failed");
        }
    }

    [RelayCommand]
    private void ToggleProduct(ProductItemViewModel product)
    {
        NoteActivity();
        haptics.Selection();
        DismissOrderPlaced();
        product.IsSelected = !product.IsSelected;
        if (product.IsSelected)
        {
            // A product joins with the amount of the single stepper; from the second one on each has its own.
            product.Quantity = Amount;
            if (SelectedProducts.Count == 1)
            {
                SelectedProducts[0].Quantity = Amount;
            }
            SelectedProducts.Add(product);
        }
        else
        {
            SelectedProducts.Remove(product);
            if (SelectedProducts.Count == 1)
            {
                // Back to one product: the single stepper takes over its amount.
                Amount = SelectedProducts[0].Quantity;
            }
        }
        SelectedProductCount = Products.Count(p => p.IsSelected);
        UpdateCategoryCounts();
    }

    /// <summary>Shows only the products of the chip (all of them for "Alles"); the selection stays.</summary>
    [RelayCommand]
    private void SelectCategory(CategoryChipViewModel chip)
    {
        NoteActivity();
        if (chip.IsActive)
        {
            return;
        }
        haptics.Selection();
        SetActiveCategory(chip.Key);
    }

    [RelayCommand]
    private void ToggleUser(UserItemViewModel user)
    {
        NoteActivity();
        haptics.Selection();
        DismissOrderPlaced();
        user.IsSelected = !user.IsSelected;
        SelectedUserCount = _allUsers.Count(u => u.IsSelected);
        if (SelectedUserCount < 2)
        {
            Split = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanDecreaseAmount))]
    private void DecreaseAmount() => Amount = Math.Max(MinAmount, Amount - 1);

    [RelayCommand(CanExecute = nameof(CanIncreaseAmount))]
    private void IncreaseAmount() => Amount = Math.Min(MaxAmount, Amount + 1);

    private bool CanDecreaseAmount() => Amount > MinAmount;
    private bool CanIncreaseAmount() => Amount < MaxAmount;

    partial void OnAmountChanged(int value)
    {
        NoteActivity();
        var clamped = Math.Clamp(value, MinAmount, MaxAmount);
        if (clamped != value)
        {
            Amount = clamped;
        }
    }

    partial void OnSplitChanged(bool value)
    {
        NoteActivity();
        if (value && !CanSplit)
        {
            Split = false;
        }
    }

    partial void OnUserQueryChanged(string value)
    {
        NoteActivity();
        ApplyUserFilter();
    }

    /// <summary>
    /// The Idempotency-Key of an order that may or may not have arrived (no answer, or a server error). Sending the
    /// same order again reuses it, so the API charges once; any other order gets a new key.
    /// </summary>
    private (string Fingerprint, string Key)? _pendingRequest;

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (!CanSubmit)
        {
            if (CannotOrder)
            {
                await dialogs.AlertAsync(Texts.Error, CannotOrderText);
            }
            return;
        }

        NoteActivity();
        IsSubmitting = true;
        try
        {
            var lines = OrderLines();
            var sameAmount = lines.All(l => l.Amount == lines[0].Amount);
            var order = new OrderSubmit(
                lines.Select(l => l.Product.Id).ToList(),
                _allUsers.Where(u => u.IsSelected).Select(u => Guid.Parse(u.Id)).ToList(),
                sameAmount ? lines[0].Amount : Amount,
                Split && SelectedUserCount > 1,
                // Only when the amounts differ, so the request stays the same as before otherwise.
                sameAmount ? null : lines.ToDictionary(l => l.Product.Id, l => l.Amount));
            var fingerprint = string.Join('|',
                string.Join(',', order.Products.Order()),
                string.Join(',', order.Users.Order()),
                order.Amount,
                order.Split,
                string.Join(',', lines.Select(l => $"{l.Product.Id}={l.Amount}").Order()));
            var pending = _pendingRequest is { } previous && previous.Fingerprint == fingerprint
                ? previous
                : (Fingerprint: fingerprint, Key: Guid.NewGuid().ToString());
            _pendingRequest = pending;
            var total = Summary?.Total ?? 0;
            var description = DescribeOrder(lines);
            var detail = Texts.OrderPlacedDetail(sameAmount ? $"{lines[0].Amount}× {string.Join(", ", lines.Select(l => l.Product.Name))}" : description,
                total.ToString("C", Dutch));
            var queued = new QueuedOrder
            {
                Key = pending.Key,
                Order = order,
                Description = description,
                People = _allUsers.Where(u => u.IsSelected).Select(u => u.DisplayName).ToList(),
                Total = total,
                CreatedAt = time.GetUtcNow(),
            };

            // No network, or orders still waiting (they go first, in order): straight into the queue.
            if ((!network.IsOnline || HasPendingQueue()) && await QueueOrderAsync(queued, detail))
            {
                _ = queue.SendPendingAsync();
                return;
            }

            OrderPlaced? placed;
            try
            {
                placed = await api.SubmitOrderAsync(order, pending.Key, CancellationToken.None);
            }
            catch (Exception ex) when (OrderQueue.IsConnectionFailure(ex))
            {
                // No answer: it may or may not have arrived. The queue sends it again with the same key.
                logger.LogWarning(ex, "Submitting order failed; queueing it");
                if (await QueueOrderAsync(queued, detail))
                {
                    return;
                }
                throw;
            }
            _pendingRequest = null;
            haptics.Success();
            var forYourself = _allUsers.Any(u => u.IsSelf && u.IsSelected);
            ClearAfterOrder();

            await Task.WhenAll(RefreshUserQuietlyAsync(), achievements.CheckAsync());
            ApplySaldo();
            ShowOrderPlacedFor(detail, forYourself ? Me?.Saldo.ToString("C", Dutch) : null, placed);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or FormatException)
        {
            // Only a lost or failed answer may have been placed after all; a refusal (4xx) wasn't.
            if (ex is ApiException { StatusCode: < HttpStatusCode.InternalServerError })
            {
                _pendingRequest = null;
            }
            haptics.Error();
            logger.LogWarning(ex, "Submitting order failed");
            if (ex is ApiException { Code: ApiException.MinimumSaldo } minimum)
            {
                // Not enough saldo: offer the way to Mijn saldo's "Zo waardeer je op".
                if (await dialogs.ConfirmAsync(Texts.OrderFailed, minimum.Message, Texts.MinimumSaldoTopUp, Texts.Close))
                {
                    await navigator.OpenAsync("orders/saldo");
                }
            }
            else
            {
                await dialogs.AlertAsync(Texts.OrderFailed, ex is ApiException api ? api.Message : Texts.OrderFailed);
            }
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    /// <summary>Removes the products (new data, or none for a pending account) and their selection.</summary>
    private void ClearProducts()
    {
        foreach (var product in Products)
        {
            product.PropertyChanged -= OnProductQuantityChanged;
        }
        Products.Clear();
        SelectedProducts.Clear();
        SelectedProductCount = 0;
    }

    private void OnProductQuantityChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ProductItemViewModel.Quantity) || sender is not ProductItemViewModel { IsSelected: true })
        {
            return;
        }
        NoteActivity();
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(SummaryText));
    }

    /// <summary>The selected products with their amounts, in the order they were picked.</summary>
    private List<(ProductItemViewModel Product, int Amount)> OrderLines() => HasProductAmounts
        ? SelectedProducts.Select(p => (p, p.Quantity)).ToList()
        : Products.Where(p => p.IsSelected).Select(p => (p, Amount)).ToList();

    /// <summary>"3× Bier, Fris" (the same amount) or "2× Bier, Cola" (an amount per product).</summary>
    internal static string DescribeOrder(IReadOnlyList<(ProductItemViewModel Product, int Amount)> lines)
    {
        if (lines.Count > 0 && lines.All(l => l.Amount == lines[0].Amount))
        {
            var names = string.Join(", ", lines.Select(l => l.Product.Name));
            return lines[0].Amount > 1 ? $"{lines[0].Amount}× {names}" : names;
        }
        return string.Join(", ", lines.Select(l => l.Amount > 1 ? $"{l.Amount}× {l.Product.Name}" : l.Product.Name));
    }

    /// <summary>Empties the form after an order, for the next one.</summary>
    private void ClearAfterOrder()
    {
        foreach (var product in Products)
        {
            product.IsSelected = false;
            product.Quantity = MinAmount;
        }
        SelectedProducts.Clear();
        SelectedProductCount = 0;
        UpdateCategoryCounts();
        Amount = MinAmount;
        Split = false;
        UserQuery = "";
        ResetSelection();
    }

    private bool HasPendingQueue()
    {
        var now = queue.Now;
        return queue.Items.Any(o => OrderQueuePolicy.IsPending(o, now));
    }

    /// <summary>Puts the order in the queue and clears the form as after a normal order. False when it couldn't.</summary>
    private async Task<bool> QueueOrderAsync(QueuedOrder order, string detail)
    {
        if (queue.UserId is null && Me is { } me)
        {
            await queue.UseUserAsync(me.Id);
        }
        if (!await queue.EnqueueAsync(order))
        {
            return false;
        }
        _pendingRequest = null;
        haptics.Success();
        ClearAfterOrder();
        SyncQueue();
        ShowOrderQueued(detail);
        return true;
    }

    /// <summary>The queue indicator: opens the sheet with the queued orders.</summary>
    [RelayCommand]
    private void OpenQueue()
    {
        NoteActivity();
        SyncQueue();
        QueueRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool CanSendQueueNow() => !IsQueueSending;

    /// <summary>"Nu versturen": tries the waiting orders now, also while the device seems offline.</summary>
    [RelayCommand(CanExecute = nameof(CanSendQueueNow))]
    private async Task SendQueueNowAsync()
    {
        NoteActivity();
        var sent = await queue.SendPendingAsync(manual: true);
        SyncQueue();
        if (sent > 0)
        {
            haptics.Success();
            await dialogs.ToastAsync(Texts.QueueSent(sent));
        }
        else if (queue.IsWaitingForSignIn)
        {
            await dialogs.AlertAsync(Texts.QueueTitle, Texts.QueueWaitingForSignIn);
        }
        else if (HasPendingQueue())
        {
            await dialogs.ToastAsync(Texts.QueueStillOffline);
        }
    }

    /// <summary>Sends a refused or too old order again, by hand (a too old one after a warning).</summary>
    [RelayCommand]
    private async Task RetryQueuedAsync(QueuedOrderItemViewModel item)
    {
        NoteActivity();
        if (item.IsStale && !await dialogs.ConfirmAsync(Texts.QueueStale, Texts.QueueStaleHint, Texts.QueueRetry, Texts.Cancel))
        {
            return;
        }
        var result = await queue.RetryAsync(item.Key);
        SyncQueue();
        switch (result)
        {
            case QueuedOrderResult.Sent:
                haptics.Success();
                await dialogs.ToastAsync(Texts.QueueSent(1));
                break;
            case QueuedOrderResult.Refused:
                haptics.Error();
                await dialogs.AlertAsync(Texts.OrderFailed,
                    queue.Items.FirstOrDefault(o => o.Key == item.Key)?.FailureMessage ?? Texts.OrderFailed);
                break;
            case QueuedOrderResult.SignInRequired:
                await dialogs.AlertAsync(Texts.QueueTitle, Texts.QueueWaitingForSignIn);
                break;
            case QueuedOrderResult.Retry:
                await dialogs.ToastAsync(Texts.QueueStillOffline);
                break;
        }
    }

    /// <summary>Removes a queued order without sending it, after a confirmation.</summary>
    [RelayCommand]
    private async Task DeleteQueuedAsync(QueuedOrderItemViewModel item)
    {
        NoteActivity();
        if (!await dialogs.ConfirmAsync(Texts.ConfirmDeleteQueuedTitle, Texts.ConfirmDeleteQueued(item.Title), Texts.Delete, Texts.Cancel))
        {
            return;
        }
        await queue.RemoveAsync(item.Key);
        SyncQueue();
    }

    /// <summary>Copies the queue's state into the indicator and the sheet.</summary>
    private void SyncQueue()
    {
        var now = queue.Now;
        var items = queue.Items;
        var waiting = items.Count(o => !OrderQueuePolicy.IsFailed(o));
        var failed = items.Count - waiting;
        QueueItems = items.Select(o => new QueuedOrderItemViewModel(o, now)).ToList();
        HasQueue = items.Count > 0;
        QueueNeedsAttention = items.Any(o => !OrderQueuePolicy.IsPending(o, now));
        QueueText = (waiting, failed) switch
        {
            (0, 0) => null,
            (> 0, 0) => Texts.QueueWaiting(waiting),
            (0, > 0) => Texts.QueueFailedCount(failed),
            _ => $"{Texts.QueueWaiting(waiting)} · {Texts.QueueFailedCount(failed)}",
        };
        IsQueueSending = queue.IsSending;
        IsQueueWaitingForSignIn = queue.IsWaitingForSignIn;
    }

    private void OnQueueChanged(object? sender, EventArgs e)
    {
        SyncQueue();
        // Sending refreshes the user: the saldo in your row follows.
        ApplySaldo();
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        if (network.IsOnline && IsOffline && !IsLoading)
        {
            ConnectionRestored?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Hides the order confirmation (a tap on it, or a new selection).</summary>
    [RelayCommand]
    private void DismissOrderPlaced()
    {
        NoteActivity();
        StopOrderPlacedTimer();
        ShowOrderPlaced = false;
        CanUndo = false;
    }

    private bool CanUndoNow() => CanUndo && !IsUndoing;

    /// <summary>Undoes the order just placed: the saldo is refunded and the confirmation goes away.</summary>
    [RelayCommand(CanExecute = nameof(CanUndoNow))]
    private async Task UndoAsync()
    {
        var ids = _undoOrderIds;
        if (ids.Count == 0)
        {
            return;
        }
        NoteActivity();
        IsUndoing = true;
        StopOrderPlacedTimer();
        try
        {
            await api.UndoOrdersAsync(ids, CancellationToken.None);
            haptics.Success();
            DismissOrderPlaced();
            await RefreshUserQuietlyAsync();
            ApplySaldo();
            await dialogs.ToastAsync(Texts.OrderUndone);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            haptics.Error();
            logger.LogWarning(ex, "Undoing the order failed");
            DismissOrderPlaced();
            await dialogs.AlertAsync(Texts.Error, Texts.UndoFailed);
        }
        finally
        {
            _undoOrderIds = [];
            IsUndoing = false;
        }
    }

    /// <summary>The page is on screen: on a kiosk the idle time starts counting.</summary>
    public void Activate()
    {
        _active = true;
        if (!_subscribed)
        {
            _subscribed = true;
            queue.Changed += OnQueueChanged;
            network.Changed += OnNetworkChanged;
        }
        SyncQueue();
        NoteActivity();
    }

    /// <summary>The page left the screen (another tab, the screensaver, the app in the background).</summary>
    public void Deactivate()
    {
        _active = false;
        if (_subscribed)
        {
            _subscribed = false;
            queue.Changed -= OnQueueChanged;
            network.Changed -= OnNetworkChanged;
        }
        StopIdleTimer();
    }

    /// <summary>Someone touched the page (a tap, a scroll, typing): on a kiosk the idle time starts again.</summary>
    public void NoteActivity()
    {
        if (!_active || _resettingForIdle || !IsKiosk)
        {
            return;
        }
        StopIdleTimer();
        var timer = _idleTimer = new CancellationTokenSource();
        _ = RunIdleTimerAsync(timer.Token);
    }

    private async Task RunIdleTimerAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(KioskResetAfter, time, cancellation);
            while (IsSubmitting)
            {
                await Task.Delay(KioskResetAfter, time, cancellation);
            }
            ClearForNextPerson();
            await Task.Delay(KioskScreensaverAfter - KioskResetAfter, time, cancellation);
        }
        catch (OperationCanceledException)
        {
            return; // touched again, or the page left the screen
        }

        await navigator.ShowScreensaverAsync();
        // Back from the screensaver: count again (Activate may already have).
        NoteActivity();
    }

    /// <summary>Clears what the previous person left, so nobody orders on their behalf by accident.</summary>
    private void ClearForNextPerson()
    {
        _resettingForIdle = true;
        try
        {
            _pendingRequest = null;
            StopOrderPlacedTimer();
            ShowOrderPlaced = false;
            CanUndo = false;
            _undoOrderIds = [];
            ClearAfterOrder();
            SetActiveCategory(CategoryChipViewModel.AllKey);
        }
        finally
        {
            _resettingForIdle = false;
        }
        ResetForNextPerson?.Invoke(this, EventArgs.Empty);
    }

    private void StopIdleTimer()
    {
        _idleTimer?.Cancel();
        _idleTimer?.Dispose();
        _idleTimer = null;
    }

    /// <summary>Your frequently ordered products first (in that order), then the rest as the API sorted them.</summary>
    public static IEnumerable<OrderProduct> FrequentFirst(IReadOnlyList<OrderProduct> products, IReadOnlyList<Guid> frequentIds)
    {
        var rank = frequentIds.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        return products.Where(p => rank.ContainsKey(p.Id)).OrderBy(p => rank[p.Id])
            .Concat(products.Where(p => !rank.ContainsKey(p.Id)));
    }

    /// <summary>
    /// Products in category order (the admin's order, <paramref name="categories"/> sorted already), products without
    /// a known category last; the API's order within a category.
    /// </summary>
    public static IEnumerable<OrderProduct> OrderByCategory(IReadOnlyList<OrderProduct> products, IReadOnlyList<ProductCategory> categories)
    {
        var position = categories.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i);
        // OrderBy is stable, so the API's order stays within a category.
        return products.OrderBy(p => p.CategoryId is { } id && position.TryGetValue(id, out var i) ? i : categories.Count);
    }

    private static string CategoryKeyOf(OrderProduct product, IReadOnlyList<ProductCategory> categories) =>
        product.CategoryId is { } id && categories.Any(c => c.Id == id) ? id.ToString() : CategoryChipViewModel.UncategorizedKey;

    /// <summary>The chips for the categories that have products; none when everything is in one group.</summary>
    private void BuildCategories(IReadOnlyList<ProductCategory> categories)
    {
        var active = Categories.FirstOrDefault(c => c.IsActive)?.Key ?? CategoryChipViewModel.AllKey;
        var used = Products.Select(p => p.CategoryKey).ToHashSet();
        var groups = categories.Where(c => used.Contains(c.Id.ToString()))
            .Select(c => new CategoryChipViewModel(c.Id.ToString(), c.Name))
            .ToList();
        if (groups.Count > 0 && used.Contains(CategoryChipViewModel.UncategorizedKey))
        {
            groups.Add(new CategoryChipViewModel(CategoryChipViewModel.UncategorizedKey, Texts.PosCategoryOther));
        }

        Categories.Clear();
        ShowCategories = groups.Count > 1;
        if (ShowCategories)
        {
            Categories.Add(new CategoryChipViewModel(CategoryChipViewModel.AllKey, Texts.PosCategoryAll));
            foreach (var chip in groups)
            {
                Categories.Add(chip);
            }
        }
        // A refresh keeps the chip, unless its category has no products any more.
        SetActiveCategory(Categories.Any(c => c.Key == active) ? active : CategoryChipViewModel.AllKey);
        UpdateCategoryCounts();
    }

    private void SetActiveCategory(string key)
    {
        foreach (var chip in Categories)
        {
            chip.IsActive = chip.Key == key;
        }
        ApplyCategoryFilter();
    }

    private void ApplyCategoryFilter()
    {
        var active = Categories.FirstOrDefault(c => c.IsActive)?.Key ?? CategoryChipViewModel.AllKey;
        VisibleProducts.Clear();
        foreach (var product in Products.Where(p => active == CategoryChipViewModel.AllKey || p.CategoryKey == active))
        {
            VisibleProducts.Add(product);
        }
    }

    private void UpdateCategoryCounts()
    {
        foreach (var chip in Categories)
        {
            chip.SelectedCount = chip.Key == CategoryChipViewModel.AllKey
                ? 0
                : Products.Count(p => p.IsSelected && p.CategoryKey == chip.Key);
        }
    }

    private void StopOrderPlacedTimer()
    {
        // Cancel first: that ends the pending delay, so disposing the source is safe.
        _orderPlacedTimer?.Cancel();
        _orderPlacedTimer?.Dispose();
        _orderPlacedTimer = null;
    }

    /// <summary>The confirmation for an order that went into the queue: no saldo, no undo.</summary>
    private void ShowOrderQueued(string detail)
    {
        OrderPlacedTitle = Texts.OrderQueued;
        IsOrderQueued = true;
        OrderPlacedDetail = detail;
        OrderPlacedSaldo = Texts.OrderQueuedHint;
        _undoOrderIds = [];
        CanUndo = false;
        ShowOrderPlaced = true;

        StopOrderPlacedTimer();
        var timer = _orderPlacedTimer = new CancellationTokenSource();
        _ = HideOrderPlacedLaterAsync(UndoDuration, timer.Token);
    }

    private void ShowOrderPlacedFor(string detail, string? saldo, OrderPlaced? placed)
    {
        OrderPlacedTitle = Texts.OrderPlaced;
        IsOrderQueued = false;
        OrderPlacedDetail = detail;
        OrderPlacedSaldo = saldo is null ? null : Texts.NewSaldo(saldo);

        // Offer undo until shortly before the API's deadline, at most UndoDuration.
        var undoLeft = placed is { OrderIds.Count: > 0 }
            ? DateTime.SpecifyKind(placed.UndoUntil, DateTimeKind.Utc) - time.GetUtcNow().UtcDateTime - UndoSafetyMargin
            : TimeSpan.Zero;
        _undoOrderIds = undoLeft > TimeSpan.Zero ? placed!.OrderIds : [];
        CanUndo = _undoOrderIds.Count > 0;
        ShowOrderPlaced = true;

        StopOrderPlacedTimer();
        var timer = _orderPlacedTimer = new CancellationTokenSource();
        _ = HideOrderPlacedLaterAsync(CanUndo ? (undoLeft < UndoDuration ? undoLeft : UndoDuration) : OrderPlacedDuration, timer.Token);
    }

    private async Task HideOrderPlacedLaterAsync(TimeSpan delay, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(delay, time, cancellation);
            ShowOrderPlaced = false;
            CanUndo = false;
            _undoOrderIds = [];
        }
        catch (OperationCanceledException)
        {
            // Dismissed or replaced by a newer order.
        }
    }

    /// <summary>Preselect yourself (unless you are a kiosk account).</summary>
    private void ResetSelection()
    {
        var isKiosk = IsKiosk;
        foreach (var user in _allUsers)
        {
            user.IsSelected = user.IsSelf && !isKiosk;
        }
        SelectedUserCount = _allUsers.Count(u => u.IsSelected);
        ApplyUserFilter();
    }

    /// <summary>Your saldo, in your own row (refreshed on load and after every order).</summary>
    private void ApplySaldo()
    {
        if (_allUsers.FirstOrDefault(u => u.IsSelf) is not { } self || Me is not { } user)
        {
            return;
        }
        self.SaldoText = user.Saldo.ToString("C", Dutch);
        self.IsSaldoNegative = user.Saldo < 0;
    }

    /// <summary>
    /// Filters everyone on their name, you included: while searching you're looking for someone else, so your own
    /// row only shows when it matches. Without a query your row is first (the list is sorted that way).
    /// </summary>
    private void ApplyUserFilter()
    {
        var query = UserQuery.Trim();
        VisibleUsers.Clear();
        foreach (var user in _allUsers.Where(u => query.Length == 0 || u.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
        {
            VisibleUsers.Add(user);
        }
    }

    private async Task RefreshUserQuietlyAsync()
    {
        try
        {
            await currentUser.RefreshAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Refreshing the current user failed");
        }
    }
}
