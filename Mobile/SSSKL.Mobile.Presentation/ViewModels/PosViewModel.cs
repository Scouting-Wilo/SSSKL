using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Popups;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// Native point of sale for a member's own phone: pick products and people (yourself preselected),
/// an amount and optionally split the cost. Same rules as Frontend features/pos. On a kiosk account (a shared
/// tablet at the bar) it clears the selection for the next person after a minute without a touch, and shows the
/// live display as a screensaver after two (<see cref="Activate"/>, <see cref="NoteActivity"/>).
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
    [NotifyPropertyChangedFor(nameof(Summary), nameof(SummaryText), nameof(CanSubmit))]
    public partial int SelectedProductCount { get; set; }

    public bool IsGuest => currentUser.IsGuest;

    /// <summary>A review account: it sees the POS but the API refuses its orders.</summary>
    public bool IsReadOnly => currentUser.IsReadOnly;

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
    public bool IsKiosk => currentUser.User?.IsInRole(RoleNames.Kiosk) ?? false;

    public bool CanSplit => SelectedUserCount > 1;

    public OrderSummary? Summary => OrderPricing.Calculate(
        Products.Where(p => p.IsSelected).Select(p => p.Price), SelectedUserCount, Amount, Split);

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
                Products.Clear();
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
            var me = currentUser.User?.Id;

            var categories = data.Categories.OrderBy(c => c.SortOrder).ToList();
            Products.Clear();
            foreach (var product in FrequentFirst(OrderByCategory(data.Products, categories).ToList(), data.FrequentProductIds))
            {
                Products.Add(new ProductItemViewModel(product, data.FrequentProductIds.Contains(product.Id),
                    string.IsNullOrEmpty(product.ImageUrl) ? null : endpoints.ResolveApiUrl(product.ImageUrl),
                    CategoryKeyOf(product, categories)));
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
            HasLoaded = true;
            NoteActivity();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Loading POS data failed");
            HasLoadError = await LoadFailure.ReportAsync(dialogs, haptics, HasLoaded);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void ToggleProduct(ProductItemViewModel product)
    {
        NoteActivity();
        haptics.Selection();
        DismissOrderPlaced();
        product.IsSelected = !product.IsSelected;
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
            var order = new OrderSubmit(
                Products.Where(p => p.IsSelected).Select(p => p.Id).ToList(),
                _allUsers.Where(u => u.IsSelected).Select(u => Guid.Parse(u.Id)).ToList(),
                Amount,
                Split && SelectedUserCount > 1);
            var fingerprint = string.Join('|',
                string.Join(',', order.Products.Order()),
                string.Join(',', order.Users.Order()),
                order.Amount,
                order.Split);
            var pending = _pendingRequest is { } previous && previous.Fingerprint == fingerprint
                ? previous
                : (Fingerprint: fingerprint, Key: Guid.NewGuid().ToString());
            _pendingRequest = pending;

            var placed = await api.SubmitOrderAsync(order, pending.Key, CancellationToken.None);
            _pendingRequest = null;
            haptics.Success();
            var forYourself = _allUsers.Any(u => u.IsSelf && u.IsSelected);
            var detail = Texts.OrderPlacedDetail(
                string.Join(", ", Products.Where(p => p.IsSelected).Select(p => p.Name)), Amount,
                Summary?.Total.ToString("C", Dutch) ?? "");

            foreach (var product in Products)
            {
                product.IsSelected = false;
            }
            SelectedProductCount = 0;
            UpdateCategoryCounts();
            Amount = MinAmount;
            Split = false;
            UserQuery = "";
            ResetSelection();

            await Task.WhenAll(RefreshUserQuietlyAsync(), achievements.CheckAsync());
            ApplySaldo();
            ShowOrderPlacedFor(detail, forYourself ? currentUser.User?.Saldo.ToString("C", Dutch) : null, placed);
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
            await dialogs.AlertAsync(Texts.OrderFailed, ex is ApiException api ? api.Message : Texts.OrderFailed);
        }
        finally
        {
            IsSubmitting = false;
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
        NoteActivity();
    }

    /// <summary>The page left the screen (another tab, the screensaver, the app in the background).</summary>
    public void Deactivate()
    {
        _active = false;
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
            foreach (var product in Products)
            {
                product.IsSelected = false;
            }
            SelectedProductCount = 0;
            UpdateCategoryCounts();
            SetActiveCategory(CategoryChipViewModel.AllKey);
            Amount = MinAmount;
            Split = false;
            UserQuery = "";
            ResetSelection();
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

    private void ShowOrderPlacedFor(string detail, string? saldo, OrderPlaced? placed)
    {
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
        var isKiosk = currentUser.User?.IsInRole(RoleNames.Kiosk) ?? false;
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
        if (_allUsers.FirstOrDefault(u => u.IsSelf) is not { } self || currentUser.User is not { } user)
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
