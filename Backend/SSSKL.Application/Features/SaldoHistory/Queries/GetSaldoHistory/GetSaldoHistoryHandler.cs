using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Application.Features.Orders;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.SaldoHistory.Queries.GetSaldoHistory;

internal sealed class GetSaldoHistoryHandler(
    ISaldoHistoryRepository repository,
    IApplicationUserRepository users,
    IOrderCorrectionRepository corrections,
    IGlobalSettingRepository settings,
    TimeProvider timeProvider)
    : IRequestHandler<GetSaldoHistoryQuery, SaldoHistoryDto>
{
    public const int MaxTake = 100;
    /// <summary>How far back a page may start; a member's history is a few hundred lines at most.</summary>
    public const int MaxSkip = 5_000;

    public async ValueTask<SaldoHistoryDto> Handle(GetSaldoHistoryQuery request, CancellationToken cancellationToken)
    {
        var skip = Math.Clamp(request.Skip, 0, MaxSkip);
        var take = Math.Clamp(request.Take, 1, MaxTake);
        var sources = ParseFilter(request.Filter);

        var user = await users.GetById(request.UserId);
        // The newest skip + take of each source; merged, their first skip + take are the newest overall.
        var newest = await repository.GetNewest(request.UserId, skip + take, sources);
        var merged = newest
            .OrderByDescending(i => i.CreatedOn)
            .ThenBy(i => i.Source)
            .ThenBy(i => i.Id)
            .Take(skip + take)
            .ToList();
        var count = await repository.Count(request.UserId, sources);

        // Walk back from today's saldo: the balance after a change is today's saldo minus everything newer.
        // Only possible on the full list: a filtered one leaves changes out.
        var balance = user.Saldo;
        var entries = new List<SaldoHistoryEntryDto>(take);
        for (var i = 0; i < merged.Count; i++)
        {
            var item = merged[i];
            if (i >= skip)
            {
                entries.Add(ToDto(item, sources is null ? balance : null));
            }
            balance -= item.Amount;
        }

        await AddOrderActions(entries, merged.Skip(skip).ToList());

        return new SaldoHistoryDto
        {
            Items = entries,
            TotalCount = count,
            CurrentSaldo = user.Saldo
        };
    }

    /// <summary>The sources of a filter; null for all. Unknown filters are a 400.</summary>
    internal static IReadOnlyCollection<SaldoHistorySource>? ParseFilter(string? filter) =>
        filter?.Trim().ToLowerInvariant() switch
        {
            null or "" or "all" => null,
            "orders" => [SaldoHistorySource.Order, SaldoHistorySource.Refund],
            "topups" => [SaldoHistorySource.TopUp],
            "transfers" => [SaldoHistorySource.Transfer],
            _ => throw new ArgumentException("Onbekend filter. Gebruik all, orders, topups of transfers.")
        };

    private static SaldoHistoryEntryDto ToDto(SaldoHistoryItem item, decimal? balanceAfter) => new()
    {
        Id = item.Id,
        Kind = item.Source switch
        {
            SaldoHistorySource.Order => "order",
            SaldoHistorySource.TopUp => item.Amount < 0 ? "charge" : "topUp",
            SaldoHistorySource.Refund => "refund",
            _ => item.Amount < 0 ? "transferOut" : "transferIn"
        },
        CreatedOn = item.CreatedOn,
        Amount = item.Amount,
        ProductName = item.ProductName,
        Quantity = item.Source is SaldoHistorySource.Order or SaldoHistorySource.Refund ? item.Quantity : null,
        Description = item.Description,
        OtherUserId = item.OtherUserId,
        OtherUserName = item.OtherUserName,
        BalanceAfter = balanceAfter,
        Refunded = item.Source == SaldoHistorySource.Order ? item.Refunded : null
    };

    /// <summary>What the member can still do with each order line: delete it, or ask for a correction.</summary>
    private async Task AddOrderActions(List<SaldoHistoryEntryDto> entries, IList<SaldoHistoryItem> items)
    {
        var orderIds = items.Where(i => i.Source == SaldoHistorySource.Order && !i.Refunded).Select(i => i.Id).ToList();
        if (orderIds.Count == 0) return;

        var window = await OrderSettings.GetSelfDeleteWindow(settings);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var statuses = await corrections.GetLatestStatusByOrderIds(orderIds);
        for (var i = 0; i < entries.Count; i++)
        {
            var item = items[i];
            if (item.Source != SaldoHistorySource.Order) continue;
            if (item.Refunded)
            {
                entries[i].CanDelete = false;
                entries[i].CorrectionStatus = nameof(OrderCorrectionStatus.Approved);
                continue;
            }
            entries[i].CanDelete = OrderUndo.CanDeleteOwn(new Order { CreatedOn = item.CreatedOn }, now, window);
            entries[i].CorrectionStatus = statuses.TryGetValue(item.Id, out var status) ? status.ToString() : null;
        }
    }
}
