using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.EventPolls.Commands.UpdateEventPoll;

/// <summary>Changes an open poll (creator or admin). Options sent with their id keep their answers.</summary>
public sealed record UpdateEventPollCommand(Guid Id, EventPollCreateDto Poll, string UserId) : IRequest<EventPollDto>;
