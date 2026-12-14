using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Queries.GetMonthlySpending;

/// <summary>
/// What a user spent per calendar month over the last <paramref name="Months"/> months (this month included), oldest
/// first. Months without orders are included with zero totals, so clients can draw them as is.
/// </summary>
public sealed record GetMonthlySpendingQuery(string UserId, int Months = 12) : IRequest<IReadOnlyList<MonthlySpendingDto>>;
