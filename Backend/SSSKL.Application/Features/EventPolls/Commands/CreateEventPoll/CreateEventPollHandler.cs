using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.EventPolls.Commands.CreateEventPoll;

internal sealed class CreateEventPollHandler(
    IEventPollRepository pollRepository,
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IUserRoleProvider roleProvider,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    ILogger<CreateEventPollHandler> logger) : IRequestHandler<CreateEventPollCommand, EventPollDto>
{
    public async ValueTask<EventPollDto> Handle(CreateEventPollCommand request, CancellationToken cancellationToken)
    {
        var poll = new EventPoll { CreatorId = request.CreatorId };
        EventPollAccess.ApplyDetails(poll, request.Poll);
        EventPollAccess.ApplyOptions(poll, request.Poll.Options);
        await EventPollAccess.ApplyRequiredRoles(roleRepository, poll, request.Poll.RequiredRoles);

        await pollRepository.Add(poll);

        try
        {
            var invited = (await EventPollAccess.GetInvitedUserIds(poll, userRepository, roleRepository))
                .Where(id => id != request.CreatorId)
                .ToList();
            if (invited.Count > 0)
            {
                await userNotifier.NotifyManyAsync(invited, $"Nieuwe datumpeiling: {poll.Title}",
                    "Wanneer kun jij? Geef je beschikbaarheid door.", EventPollAccess.Link(poll.Id),
                    sendPush: true, type: NotificationType.EventPolls);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The poll exists; a failed notification must not report the create as failed.
            logger.LogError(ex, "Notifying members about poll {PollId} failed", poll.Id);
        }

        var created = await pollRepository.GetExisting(poll.Id);
        var (_, isAdmin) = await EventPollAccess.GetUserAccess(roleProvider, request.CreatorId);
        return created.ToDto(request.CreatorId, isAdmin, timeProvider.GetUtcNow().UtcDateTime);
    }
}
