using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Admin.Queries.GetTreasury;

/// <summary>The treasurer's overview over the last <paramref name="Months"/> months (1–24), the current one included.</summary>
public sealed record GetTreasuryQuery(int Months = GetTreasuryQuery.DefaultMonths) : IRequest<TreasuryDto>
{
    public const int DefaultMonths = 12;
    public const int MaxMonths = 24;
}
