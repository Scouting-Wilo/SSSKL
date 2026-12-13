using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <param name="Note">Why the saldo changed, e.g. "Contributie 2027" for a charge; null for plain top-ups.</param>
/// <param name="IsCharge">A charge (negative amount) rather than a top-up.</param>
public sealed record TopUpRow(Guid Id, string AmountText, string DateText, string? Note = null, bool IsCharge = false)
{
    public static TopUpRow From(TopUpItem topUp) => new(
        topUp.Id, Display.Money(topUp.Saldo), Display.DateTimeShort(topUp.CreatedOn),
        string.IsNullOrWhiteSpace(topUp.Description) ? null : topUp.Description.Trim(), topUp.Saldo < 0);

    public bool HasNote => Note is not null;

    public string Description => Note is null ? $"{AmountText}, {DateText}" : $"{AmountText}, {Note}, {DateText}";
}

/// <summary>"Mijn saldo" (SPA orders/saldo): your current saldo and your top-ups, newest first.</summary>
public sealed partial class TopUpsViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    ILogger<TopUpsViewModel> logger) : PagedListViewModel<TopUpRow>(dialogs, logger)
{
    [ObservableProperty]
    public partial string Saldo { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSaldoNegative { get; set; }

    protected override async Task<(IReadOnlyList<TopUpRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetPersonalTopUpsAsync(skip, take);
        return (page.Items.Select(TopUpRow.From).ToList(), page.TotalCount);
    }

    protected override object KeyOf(TopUpRow item) => item.Id;

    protected override async Task OnLoadedAsync()
    {
        ApplySaldo(currentUser.User);
        try
        {
            ApplySaldo(await currentUser.RefreshAsync());
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Refreshing the current user failed");
        }
    }

    private void ApplySaldo(CurrentUser? user)
    {
        if (user is null)
        {
            return;
        }
        Saldo = Display.Money(user.Saldo);
        IsSaldoNegative = user.Saldo < 0;
    }
}
