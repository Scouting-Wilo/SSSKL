using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One row of "Mijn bestellingen".</summary>
public sealed record OrderRow(Guid Id, string ProductName, string AmountText, string PaidText, string DateText)
{
    public static OrderRow From(OrderItem order) =>
        new(order.Id, order.ProductName, $"{order.Amount}x", Display.Money(order.Paid), Display.DateTimeShort(order.CreatedOn));

    public string Description => $"{AmountText} {ProductName}, {PaidText}, {DateText}";
}

/// <summary>One bar of the monthly spending chart.</summary>
public sealed record SpendingBar(string Key, string Label, string MonthName, decimal Total, double BarHeight, string TotalText, string DetailText)
{
    /// <summary>The tallest bar, in device-independent units.</summary>
    public const double MaxHeight = 96;

    public string Description => $"{MonthName}: {TotalText}";

    public static IReadOnlyList<SpendingBar> From(IReadOnlyList<MonthlySpending> months)
    {
        var max = months.Count == 0 ? 0 : months.Max(m => m.Total);
        return months
            .OrderBy(m => m.Year).ThenBy(m => m.Month)
            .Select(m =>
            {
                var date = new DateTime(m.Year, m.Month, 1);
                var height = max <= 0 || m.Total <= 0 ? 2 : Math.Max(4, (double)(m.Total / max) * MaxHeight);
                var detail = m.Products.Count == 0
                    ? Texts.MonthlySpendingNone
                    : string.Join(", ", m.Products.Take(3).Select(p => $"{p.Amount}x {p.ProductName}"));
                return new SpendingBar(
                    $"{m.Year}-{m.Month:00}",
                    date.ToString("MMM", Display.Dutch).TrimEnd('.')[..1].ToUpperInvariant(),
                    date.ToString("MMMM yyyy", Display.Dutch),
                    m.Total,
                    height,
                    Display.Money(m.Total),
                    detail);
            })
            .ToList();
    }
}

/// <summary>
/// "Mijn bestellingen" (SPA orders/personal): your orders, newest first. You can delete one; its price
/// goes back to your saldo.
/// </summary>
public sealed partial class OrdersViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    ILogger<OrdersViewModel> logger) : PagedListViewModel<OrderRow>(dialogs, logger)
{
    protected override async Task<(IReadOnlyList<OrderRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetPersonalOrdersAsync(skip, take);
        return (page.Items.Select(OrderRow.From).ToList(), page.TotalCount);
    }

    protected override object KeyOf(OrderRow item) => item.Id;

    /// <summary>Months shown in the spending chart.</summary>
    public const int SpendingMonths = 12;

    public ObservableCollection<SpendingBar> SpendingBars { get; } = [];

    [ObservableProperty]
    public partial bool HasSpending { get; set; }

    [ObservableProperty]
    public partial string SpendingYearText { get; set; } = "";

    [ObservableProperty]
    public partial SpendingBar? SelectedBar { get; set; }

    /// <summary>The spending chart is extra: a failure only hides it.</summary>
    protected override async Task OnLoadedAsync()
    {
        try
        {
            var months = await api.GetMonthlySpendingAsync(SpendingMonths);
            var bars = SpendingBar.From(months);
            SpendingBars.Clear();
            foreach (var bar in bars)
            {
                SpendingBars.Add(bar);
            }
            SpendingYearText = Texts.MonthlySpendingYear(Display.Money(bars.Sum(b => b.Total)));
            SelectedBar = bars.Count == 0 ? null : bars[^1];
            HasSpending = bars.Any(b => b.Total > 0);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Loading the monthly spending failed");
            HasSpending = false;
        }
    }

    [RelayCommand]
    private void SelectBar(SpendingBar bar) => SelectedBar = bar;

    [RelayCommand]
    private async Task DeleteAsync(OrderRow order)
    {
        if (!await Dialogs.ConfirmAsync(Texts.ConfirmDeleteOrderTitle, Texts.ConfirmDeleteOrder(order.ProductName), Texts.Delete, Texts.Cancel))
        {
            return;
        }
        try
        {
            await api.DeleteOrderAsync(order.Id);
            Items.Remove(order);
            NotifyEmptyChanged();
            await Dialogs.ToastAsync(Texts.OrderDeleted);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Deleting order {Id} failed", order.Id);
            await Dialogs.AlertAsync(Texts.Error, ex is ApiException api ? api.Message : Texts.OrderDeleteFailed);
            return;
        }

        // The saldo changed (Kassa, Meer and Profiel show it).
        try
        {
            await currentUser.RefreshAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }
    }
}
