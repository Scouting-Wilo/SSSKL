using Mediator;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.EventPolls.Queries.GetEventPolls;

/// <summary>The polls the user may see: open ones first, then newest first.</summary>
public sealed record GetEventPollsQuery(string UserId, int Skip = 0, int Take = 15) : IRequest<PaginationObject<EventPollDto>>;
