using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Today.Queries.GetToday;

/// <summary>Today's events and the date polls the user hasn't answered.</summary>
public sealed record GetTodayQuery(string UserId) : IRequest<TodayDto>;
