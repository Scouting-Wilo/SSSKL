using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.EventPolls.Commands.CloseEventPoll;

/// <summary>Closes the poll on the picked option (creator or admin); the event can then be created from it.</summary>
public sealed record CloseEventPollCommand(Guid Id, Guid OptionId, string UserId) : IRequest<EventPollDto>;
