using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One change of the saldo on Mijn saldo.</summary>
/// <param name="Title">"2× Bier", "Opwaardering", "Naar Bram J", a charge's description.</param>
/// <param name="Detail">When, plus who placed the order, the message or the description.</param>
/// <param name="BalanceText">"Saldo € 12,50" after this change; null on a filtered list.</param>
/// <param name="IsIncoming">The saldo went up.</param>
public sealed record SaldoHistoryRow(
    Guid Id, string Kind, string Icon, string Title, string Detail, string AmountText, string? BalanceText, bool IsIncoming)
{
    public bool HasBalance => BalanceText is not null;

    public string Description => BalanceText is null
        ? $"{Title}, {AmountText}, {Detail}"
        : $"{Title}, {AmountText}, {Detail}, {BalanceText}";

    public static SaldoHistoryRow From(SaldoHistoryEntry entry, DateTime nowUtc)
    {
        var when = Display.FriendlyDateTime(entry.CreatedOn, nowUtc);
        string Detail(params string?[] parts) =>
            string.Join(" · ", new[] { when }.Concat(parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim())));
        var incoming = entry.Amount > 0;
        var amount = (incoming ? "+" : "−") + Display.Money(Math.Abs(entry.Amount));
        var balance = entry.BalanceAfter is { } after ? Texts.SaldoBalanceAfter(Display.Money(after)) : null;
        var other = entry.OtherUserName ?? "?";

        var (icon, title, detail) = entry.Kind switch
        {
            "order" => (Icons.ShoppingCart, $"{entry.Quantity ?? 1}× {entry.ProductName}".Trim(),
                Detail(entry.OtherUserName is null ? null : Texts.SaldoPlacedBy(entry.OtherUserName))),
            "topUp" => (Icons.Wallet, Texts.SaldoKindTopUp, Detail(entry.Description)),
            "charge" => (Icons.Receipt, string.IsNullOrWhiteSpace(entry.Description) ? Texts.SaldoKindCharge : entry.Description.Trim(),
                Detail(string.IsNullOrWhiteSpace(entry.Description) ? null : Texts.SaldoKindCharge)),
            "transferIn" => (Icons.ArrowDownLeft, Texts.SaldoTransferFrom(other), Detail(entry.Description)),
            "transferOut" => (Icons.Send, Texts.SaldoTransferToName(other), Detail(entry.Description)),
            _ => (Icons.Wallet, string.IsNullOrWhiteSpace(entry.Description) ? Texts.SaldoKindOther : entry.Description.Trim(), Detail()),
        };
        return new SaldoHistoryRow(entry.Id, entry.Kind, icon, title, detail, amount, balance, incoming);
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
    ILogger<TopUpsViewModel> logger) : PagedListViewModel<SaldoHistoryRow>(dialogs, logger)
{
    [ObservableProperty]
    public partial string Saldo { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSaldoNegative { get; set; }

    [ObservableProperty]
    public partial SaldoHistoryFilter Filter { get; set; } = SaldoHistoryFilter.All;

    protected override async Task<(IReadOnlyList<SaldoHistoryRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetSaldoHistoryAsync(skip, take, Filter);
        if (skip == 0)
        {
            ApplySaldo(page.CurrentSaldo);
        }
        var now = time.GetUtcNow().UtcDateTime;
        return (page.Items.Select(e => SaldoHistoryRow.From(e, now)).ToList(), page.TotalCount);
    }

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
        try
        {
            await currentUser.RefreshAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }
    }

    private void ApplySaldo(decimal saldo)
    {
        Saldo = Display.Money(saldo);
        IsSaldoNegative = saldo < 0;
    }
}
