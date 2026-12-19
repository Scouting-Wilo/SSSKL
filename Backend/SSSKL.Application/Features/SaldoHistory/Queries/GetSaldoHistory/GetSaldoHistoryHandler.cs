using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.SaldoHistory.Queries.GetSaldoHistory;

internal sealed class GetSaldoHistoryHandler(ISaldoHistoryRepository repository, IApplicationUserRepository users)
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
            "orders" => [SaldoHistorySource.Order],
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
            _ => item.Amount < 0 ? "transferOut" : "transferIn"
        },
        CreatedOn = item.CreatedOn,
        Amount = item.Amount,
        ProductName = item.ProductName,
        Quantity = item.Source == SaldoHistorySource.Order ? item.Quantity : null,
        Description = item.Description,
        OtherUserId = item.OtherUserId,
        OtherUserName = item.OtherUserName,
        BalanceAfter = balanceAfter
    };
}
