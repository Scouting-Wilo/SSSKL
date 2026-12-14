using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.EventPolls.Queries.GetEventPollById;

public sealed record GetEventPollByIdQuery(Guid Id, string UserId) : IRequest<EventPollDto>;
