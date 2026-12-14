using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Application.Util;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Orders.Queries.GetMonthlySpending;

internal sealed class GetMonthlySpendingHandler(IOrderRepository orderRepository, TimeProvider timeProvider)
    : IRequestHandler<GetMonthlySpendingQuery, IReadOnlyList<MonthlySpendingDto>>
{
    public const int MaxMonths = 36;

    public async ValueTask<IReadOnlyList<MonthlySpendingDto>> Handle(GetMonthlySpendingQuery request, CancellationToken cancellationToken)
    {
        var months = Math.Clamp(request.Months, 1, MaxMonths);
        var zone = DutchTime.Zone;

        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, zone);
        var firstMonth = new DateTime(nowLocal.Year, nowLocal.Month, 1, 0, 0, 0, DateTimeKind.Unspecified).AddMonths(-(months - 1));
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(firstMonth, zone);

        var orders = await orderRepository.GetPersonalSince(request.UserId, fromUtc);

        var byMonth = orders
            .GroupBy(o =>
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(o.CreatedOn, DateTimeKind.Utc), zone);
                return (local.Year, local.Month);
            })
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<MonthlySpendingDto>(months);
        for (var i = 0; i < months; i++)
        {
            var month = firstMonth.AddMonths(i);
            var monthOrders = byMonth.GetValueOrDefault((month.Year, month.Month)) ?? [];
            result.Add(new MonthlySpendingDto
            {
                Year = month.Year,
                Month = month.Month,
                Total = monthOrders.Sum(o => o.Paid),
                Amount = monthOrders.Sum(o => o.Amount),
                Products = monthOrders
                    .GroupBy(o => o.ProductNaam)
                    .Select(g => new ProductSpendingDto { ProductName = g.Key, Amount = g.Sum(o => o.Amount), Total = g.Sum(o => o.Paid) })
                    .OrderByDescending(p => p.Total)
                    .ThenBy(p => p.ProductName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList()
            });
        }

        return result;
    }
}
