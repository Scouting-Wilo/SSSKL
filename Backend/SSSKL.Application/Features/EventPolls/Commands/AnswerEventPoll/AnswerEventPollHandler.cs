using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.EventPolls.Commands.AnswerEventPoll;

internal sealed class AnswerEventPollHandler(
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<AnswerEventPollCommand, EventPollDto>
{
    public async ValueTask<EventPollDto> Handle(AnswerEventPollCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Answer))
            throw new ArgumentException("Onbekend antwoord.");

        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, request.PollId, request.UserId);
        if (poll.Options.All(o => o.Id != request.OptionId))
            throw new NotFoundException("Option not found");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (poll.IsVotingClosed(now))
            throw new ConflictException(poll.IsClosed ? "Deze peiling is gesloten." : "De deadline van deze peiling is verstreken.");

        await pollRepository.SetVote(request.OptionId, request.UserId, request.Answer, now);

        var updated = await pollRepository.GetExisting(poll.Id);
        return updated.ToDto(request.UserId, isAdmin, now);
    }
}
