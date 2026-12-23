using System.Globalization;
using Mediator;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Admin.Queries.GetTreasury;

internal sealed class GetTreasuryHandler(
    IAdminOverviewRepository overviewRepository,
    TimeProvider timeProvider) : IRequestHandler<GetTreasuryQuery, TreasuryDto>
{
    public async ValueTask<TreasuryDto> Handle(GetTreasuryQuery request, CancellationToken cancellationToken)
    {
        if (request.Months is < 1 or > GetTreasuryQuery.MaxMonths)
            throw new ArgumentException($"Kies 1 tot {GetTreasuryQuery.MaxMonths} maanden.");

        var today = DutchTime.ToLocal(timeProvider.GetUtcNow().UtcDateTime);
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-(request.Months - 1));
        var fromUtc = DutchTime.StartOfDayUtc(firstMonth);

        var debtors = await overviewRepository.GetMembersBelow(0m);
        var totalSaldo = await overviewRepository.GetTotalSaldo();
        var orders = await overviewRepository.GetOrdersSince(fromUtc);
        var topUps = await overviewRepository.GetTopUpsSince(fromUtc);

        var months = Enumerable.Range(0, request.Months)
            .Select(i => firstMonth.AddMonths(request.Months - 1 - i))
            .Select(month =>
            {
                bool InMonth(MoneyMovement m)
                {
                    var local = DutchTime.ToLocal(m.CreatedOn);
                    return local.Year == month.Year && local.Month == month.Month;
                }
                var monthOrders = orders.Where(InMonth).ToList();
                var monthTopUps = topUps.Where(InMonth).ToList();
                return new TreasuryMonthDto
                {
                    Month = month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    Revenue = monthOrders.Sum(o => o.Amount),
                    Items = monthOrders.Sum(o => o.Items),
                    TopUps = monthTopUps.Where(t => t.Amount > 0).Sum(t => t.Amount),
                    Charges = -monthTopUps.Where(t => t.Amount < 0).Sum(t => t.Amount),
                };
            })
            .ToList();

        var totalDebt = -debtors.Sum(d => d.Saldo);
        return new TreasuryDto
        {
            TotalSaldo = totalSaldo,
            TotalDebt = totalDebt,
            TotalCredit = totalSaldo + totalDebt,
            Debtors = debtors.Select(d => new TreasuryDebtorDto
            {
                UserId = d.UserId,
                FullName = new ApplicationUser { Name = d.Name ?? string.Empty, Surname = d.Surname ?? string.Empty, UserName = d.UserName }.FullName,
                Saldo = d.Saldo,
                LastOrderOn = d.LastOrderOn,
                ArchivedOn = d.ArchivedOn,
            }).ToList(),
            Months = months,
        };
    }
}
