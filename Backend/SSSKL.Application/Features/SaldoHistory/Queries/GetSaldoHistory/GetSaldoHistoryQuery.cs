using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.SaldoHistory.Queries.GetSaldoHistory;

/// <summary>
/// Everything that changed the user's saldo (orders, top-ups and charges, transfers), newest first, with the
/// balance after each change. <paramref name="Filter"/>: null or <c>all</c>, <c>orders</c>, <c>topups</c> (top-ups
/// and charges) or <c>transfers</c>.
/// </summary>
public sealed record GetSaldoHistoryQuery(string UserId, int Skip, int Take, string? Filter = null) : IRequest<SaldoHistoryDto>;
