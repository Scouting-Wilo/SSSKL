using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.EventPolls.Commands.CreateEventPoll;

/// <summary>Opens a date poll and notifies everyone who may answer it.</summary>
public sealed record CreateEventPollCommand(EventPollCreateDto Poll, string CreatorId) : IRequest<EventPollDto>;
