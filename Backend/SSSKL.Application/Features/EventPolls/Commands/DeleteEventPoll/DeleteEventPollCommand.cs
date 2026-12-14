using Mediator;

namespace SSSKL.Application.Features.EventPolls.Commands.DeleteEventPoll;

/// <summary>Deletes a poll with its answers (creator or admin). An event created from it stays.</summary>
public sealed record DeleteEventPollCommand(Guid Id, string UserId) : IRequest;
