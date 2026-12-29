using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One change of the saldo on Mijn saldo.</summary>
/// <param name="Title">"2× Bier", "Opwaardering", "Naar Bram J", a charge's description.</param>
/// <param name="Detail">The time (the day is the heading above), plus who placed the order, the message or the description.</param>
/// <param name="BalanceText">"Saldo € 12,50" after this change; null on a filtered list.</param>
/// <param name="IsIncoming">The saldo went up.</param>
/// <param name="CanDelete">Orders: you can still delete it yourself.</param>
/// <param name="CorrectionStatus">Orders: Pending, Approved or Rejected when a correction was asked for.</param>
/// <param name="IsActionable">An order line that opens "Verwijderen" or "Klopt niet?" when tapped.</param>
public sealed record SaldoHistoryRow(
    Guid Id, string Kind, string Icon, string Title, string Detail, string AmountText, string? BalanceText, bool IsIncoming,
    bool CanDelete = false, string? CorrectionStatus = null, bool IsActionable = false, string? ProductName = null)
{
    /// <summary>Row positions within a day's card, for the page's corners (like the SPA's list per day).</summary>
    public const string Single = "single", First = "first", Middle = "middle", Last = "last";

    /// <summary>The day heading this line falls under: "Vandaag", "Gisteren", "za 20 jun".</summary>
    public string Day { get; init; } = "";

    /// <summary>The first line of its day: the day heading shows above it and the day's card starts here.</summary>
    public bool IsFirstInDay { get; init; } = true;

    /// <summary>The last line of its day (so far): the day's card ends here.</summary>
    public bool IsLastInDay { get; init; } = true;

    /// <summary>An order an approved correction refunded: struck through, with a "Teruggestort" tag.</summary>
    public bool IsRefunded { get; init; }

    public string Position => (IsFirstInDay, IsLastInDay) switch
    {
        (true, true) => Single,
        (true, false) => First,
        (false, true) => Last,
        _ => Middle,
    };

    public bool IsCorrectionPending => !IsRefunded && CorrectionStatus == "Pending";

    public bool HasBalance => BalanceText is not null;

    /// <summary>A correction can be asked for: too late to delete, and none waiting or approved.</summary>
    public bool CanRequestCorrection => IsActionable && !CanDelete && CorrectionStatus is null or "Rejected";

    public string Description => string.Join(", ", new[]
    {
        Title, AmountText, $"{Day} {Detail}".Trim(), IsRefunded ? Texts.SaldoRefunded : null, IsCorrectionPending ? Texts.CorrectionPending : null,
        BalanceText,
    }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>
    /// Sets the day positions of a page of lines, continuing the day of <paramref name="previous"/> (the last line
    /// already shown) when the page starts on that day.
    /// </summary>
    public static IReadOnlyList<SaldoHistoryRow> ArrangeDays(IReadOnlyList<SaldoHistoryRow> rows, SaldoHistoryRow? previous = null)
    {
        var arranged = new List<SaldoHistoryRow>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            var before = i == 0 ? previous : rows[i - 1];
            var after = i + 1 < rows.Count ? rows[i + 1] : null;
            arranged.Add(rows[i] with { IsFirstInDay = before?.Day != rows[i].Day, IsLastInDay = after?.Day != rows[i].Day });
        }
        return arranged;
    }

    public static SaldoHistoryRow From(SaldoHistoryEntry entry, DateTime nowUtc)
    {
        var when = Display.ToLocal(entry.CreatedOn).ToString("HH:mm", Display.Dutch);
        string Detail(params string?[] parts) =>
            string.Join(" · ", new[] { when }.Concat(parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim())));
        var incoming = entry.Amount > 0;
        var amount = (incoming ? "+" : "−") + Display.Money(Math.Abs(entry.Amount));
        var balance = entry.BalanceAfter is { } after ? Texts.SaldoBalanceAfter(Display.Money(after)) : null;
        var other = entry.OtherUserName ?? "?";

        var product = $"{entry.Quantity ?? 1}× {entry.ProductName}".Trim();
        var refunded = entry.Refunded == true;

        var (icon, title, detail) = entry.Kind switch
        {
            "order" => (Icons.ShoppingCart, product,
                Detail(entry.OtherUserName is null ? null : Texts.SaldoPlacedBy(entry.OtherUserName))),
            "refund" => (Icons.ArrowBackUp, Texts.SaldoKindRefund(product), Detail(entry.Description)),
            "topUp" => (Icons.Wallet, Texts.SaldoKindTopUp, Detail(entry.Description)),
            "charge" => (Icons.Receipt, string.IsNullOrWhiteSpace(entry.Description) ? Texts.SaldoKindCharge : entry.Description.Trim(),
                Detail(string.IsNullOrWhiteSpace(entry.Description) ? null : Texts.SaldoKindCharge)),
            "transferIn" => (Icons.ArrowDownLeft, Texts.SaldoTransferFrom(other), Detail(entry.Description)),
            "transferOut" => (Icons.Send, Texts.SaldoTransferToName(other), Detail(entry.Description)),
            _ => (Icons.Wallet, string.IsNullOrWhiteSpace(entry.Description) ? Texts.SaldoKindOther : entry.Description.Trim(), Detail()),
        };
        // An older API sends no CanDelete: then the line can't be acted on here.
        var actionable = entry.Kind == "order" && !refunded && entry.CanDelete is not null;
        return new SaldoHistoryRow(entry.Id, entry.Kind, icon, title, detail, amount, balance, incoming,
            entry.CanDelete == true, entry.CorrectionStatus, actionable, entry.ProductName)
        {
            Day = Display.FriendlyDay(entry.CreatedOn, nowUtc),
            IsRefunded = refunded,
        };
    }
}

/// <summary>
/// "Mijn saldo" (SPA orders/saldo): your current saldo and everything that changed it (orders, top-ups and charges,
/// transfers), newest first, with the saldo after each change.
/// </summary>
public sealed partial class TopUpsViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    TimeProvider time,
    IClipboardService clipboard,
    IExternalLauncher launcher,
    IAppNavigator navigator,
    ILogger<TopUpsViewModel> logger) : PagedListViewModel<SaldoHistoryRow>(dialogs, logger)
{
    /// <summary>Longest correction reason the API accepts.</summary>
    public const int MaxCorrectionReasonLength = 500;

    /// <summary>"Zo waardeer je op", as admins set it; null while not loaded or not set.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInstructions), nameof(InstructionsText), nameof(HasInstructionsText), nameof(Iban), nameof(HasIban),
        nameof(AccountNameText), nameof(HasAccountName), nameof(HasPaymentLink))]
    public partial TopUpInstructions? Instructions { get; set; }

    public bool HasInstructions => Instructions?.Configured == true;
    public string? InstructionsText => Instructions?.Text;
    public bool HasInstructionsText => !string.IsNullOrWhiteSpace(Instructions?.Text);
    public string? Iban => Instructions?.Iban;
    public bool HasIban => !string.IsNullOrWhiteSpace(Instructions?.Iban);
    public string? AccountNameText => string.IsNullOrWhiteSpace(Instructions?.AccountName) ? null : Texts.TopUpAccountName(Instructions.AccountName);
    public bool HasAccountName => AccountNameText is not null;
    public bool HasPaymentLink => Uri.TryCreate(Instructions?.PaymentLink, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>The instructions are unfolded; they start open while the saldo is negative.</summary>
    [ObservableProperty]
    public partial bool IsInstructionsOpen { get; set; }

    [ObservableProperty]
    public partial string Saldo { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSaldoNegative { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFilteredNote))]
    public partial SaldoHistoryFilter Filter { get; set; } = SaldoHistoryFilter.All;

    /// <summary>The filter chips above the list (Alles, Bestellingen, Opwaarderingen, Overmakingen), like the SPA's.</summary>
    public IReadOnlyList<SaldoFilterChip> FilterChips { get; } =
    [
        new(SaldoHistoryFilter.All, Texts.SaldoFilterAll) { IsActive = true },
        new(SaldoHistoryFilter.Orders, Texts.SaldoFilterOrders),
        new(SaldoHistoryFilter.TopUps, Texts.SaldoFilterTopUps),
        new(SaldoHistoryFilter.Transfers, Texts.SaldoFilterTransfers),
    ];

    /// <summary>"Saldo overmaken" under the title, unless admins switched transfers off.</summary>
    public bool ShowsTransfer => currentUser.IsFeatureEnabled(AppFeatures.SaldoTransfers);

    /// <summary>Below a filtered list: the balance after each line is only on "Alles".</summary>
    public bool ShowsFilteredNote => Filter != SaldoHistoryFilter.All && Items.Count > 0;

    partial void OnFilterChanged(SaldoHistoryFilter value)
    {
        foreach (var chip in FilterChips)
        {
            chip.IsActive = chip.Value == value;
        }
    }

    protected override async Task<(IReadOnlyList<SaldoHistoryRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetSaldoHistoryAsync(skip, take, Filter);
        if (skip == 0)
        {
            ApplySaldo(page.CurrentSaldo);
        }
        var now = time.GetUtcNow().UtcDateTime;
        var previous = skip == 0 || Items.Count == 0 ? null : Items[^1];
        var rows = SaldoHistoryRow.ArrangeDays(page.Items.Select(e => SaldoHistoryRow.From(e, now)).ToList(), previous);
        // The next page goes on with the same day: the day's card no longer ends at the line shown last.
        if (previous is not null && rows.Count > 0 && !rows[0].IsFirstInDay)
        {
            Items[^1] = previous with { IsLastInDay = false };
        }
        return (rows, page.TotalCount);
    }

    [RelayCommand]
    private Task OpenTransferAsync() => navigator.OpenAsync(NativeRoutes.SaldoTransferPath);

    // The same order line can't come twice, but a top-up and an order could share an id in theory.
    protected override object KeyOf(SaldoHistoryRow item) => (item.Kind, item.Id);

    [RelayCommand]
    private async Task SetFilterAsync(SaldoHistoryFilter filter)
    {
        if (filter == Filter)
        {
            return;
        }
        Filter = filter;
        await LoadAsync();
    }

    // The Profiel tab and the widget show the same saldo: keep the shared user in step.
    protected override async Task OnLoadedAsync()
    {
        OnPropertyChanged(nameof(ShowsFilteredNote));
        try
        {
            await currentUser.RefreshAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }
        OnPropertyChanged(nameof(ShowsTransfer));

        // Optional: without instructions the page works as before.
        try
        {
            Instructions = await api.GetTopUpInstructionsAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Loading the top-up instructions failed");
        }
    }

    private void ApplySaldo(decimal saldo)
    {
        Saldo = Display.Money(saldo);
        IsSaldoNegative = saldo < 0;
        if (IsSaldoNegative)
        {
            IsInstructionsOpen = true;
        }
    }

    [RelayCommand]
    private void ToggleInstructions() => IsInstructionsOpen = !IsInstructionsOpen;

    [RelayCommand]
    private async Task CopyIbanAsync()
    {
        if (Iban is not { } iban)
        {
            return;
        }
        await clipboard.SetTextAsync(iban.Replace(" ", "", StringComparison.Ordinal));
        await Dialogs.ToastAsync(Texts.TopUpIbanCopied);
    }

    [RelayCommand]
    private async Task OpenPaymentLinkAsync()
    {
        if (HasPaymentLink)
        {
            await launcher.OpenAsync(new Uri(Instructions!.PaymentLink!));
        }
    }

    /// <summary>A tapped order line: delete it while that's still allowed, otherwise ask an admin for a correction.</summary>
    [RelayCommand]
    private async Task OpenRowAsync(SaldoHistoryRow row)
    {
        if (!row.IsActionable)
        {
            return;
        }
        if (row.CanDelete)
        {
            var choice = await Dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, Texts.Delete);
            if (choice == Texts.Delete)
            {
                await DeleteAsync(row);
            }
        }
        else if (row.CanRequestCorrection)
        {
            var choice = await Dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, null, Texts.SaldoOrderWrong);
            if (choice == Texts.SaldoOrderWrong)
            {
                await RequestCorrectionAsync(row);
            }
        }
        else
        {
            await Dialogs.AlertAsync(row.Title, Texts.SaldoOrderCorrectionPending);
        }
    }

    private async Task DeleteAsync(SaldoHistoryRow row)
    {
        if (!await Dialogs.ConfirmAsync(Texts.ConfirmDeleteOrderTitle, Texts.ConfirmDeleteOrder(row.ProductName ?? row.Title), Texts.Delete, Texts.Cancel))
        {
            return;
        }
        try
        {
            await api.DeleteOrderAsync(row.Id);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Deleting order {Id} failed", row.Id);
            await Dialogs.AlertAsync(Texts.Error, ex is ApiException api ? api.Message : Texts.OrderDeleteFailed);
            return;
        }
        await Dialogs.ToastAsync(Texts.OrderDeleted);
        // The balance after every newer line changed too: load the list again.
        await LoadAsync();
    }

    private async Task RequestCorrectionAsync(SaldoHistoryRow row)
    {
        var reason = await Dialogs.PromptAsync(
            Texts.CorrectionTitle,
            Texts.CorrectionMessage($"{row.Title}, {row.Detail}"),
            Texts.CorrectionSend,
            Texts.Cancel,
            Texts.CorrectionPlaceholder,
            MaxCorrectionReasonLength);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return;
        }
        try
        {
            await api.RequestOrderCorrectionAsync(row.Id, reason.Trim());
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Requesting a correction for order {Id} failed", row.Id);
            await Dialogs.AlertAsync(Texts.Error, ex is ApiException api ? api.Message : Texts.CorrectionFailed);
            return;
        }
        var index = Items.IndexOf(row);
        if (index >= 0)
        {
            Items[index] = row with { CorrectionStatus = "Pending" };
        }
        await Dialogs.ToastAsync(Texts.CorrectionSent);
    }
}

/// <summary>One filter chip above Mijn saldo's list.</summary>
public sealed partial class SaldoFilterChip(SaldoHistoryFilter value, string label) : ObservableObject
{
    public SaldoHistoryFilter Value => value;
    public string Label => label;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial bool IsActive { get; set; }

    /// <summary>For screen readers: "Bestellingen, geselecteerd".</summary>
    public string Description => IsActive ? $"{label}, {Texts.CategoryActive}" : label;
}
