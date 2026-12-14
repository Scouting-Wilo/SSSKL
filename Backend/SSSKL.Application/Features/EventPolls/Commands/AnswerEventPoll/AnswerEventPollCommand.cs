using Mediator;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.EventPolls.Commands.AnswerEventPoll;

/// <summary>Sets the user's Ja/Misschien/Nee for one option and returns the poll as it is now.</summary>
public sealed record AnswerEventPollCommand(Guid PollId, Guid OptionId, string UserId, EventPollAnswer Answer) : IRequest<EventPollDto>;
