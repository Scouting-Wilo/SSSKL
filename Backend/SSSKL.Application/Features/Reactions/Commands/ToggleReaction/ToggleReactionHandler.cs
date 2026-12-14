using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Events;

namespace SSSKL.Application.Features.Reactions.Commands.ToggleReaction;

internal sealed class ToggleReactionHandler(
    IReactionRepository reactionRepository,
    IEventRepository eventRepository,
    IApplicationUserRepository applicationUserRepository,
    IUserNotifier userNotifier,
    IDomainEventDispatcher eventDispatcher,
    IUserStatRepository userStatRepository,
    ReactionAccess reactionAccess) : IRequestHandler<ToggleReactionCommand>
{
    public async ValueTask<Unit> Handle(ToggleReactionCommand request, CancellationToken cancellationToken)
    {
        var targetType = ReactionMappings.ParseTargetType(request.TargetType);
        var targetId = request.TargetId;
        var userId = request.UserId;

        await EnsureUserHasAccess(targetId, targetType, userId);

        var existing = await reactionRepository.Find(targetId, targetType, userId, request.Content);
        if (existing != null)
        {
            await reactionRepository.Delete(existing);
            await userStatRepository.RecalculateByUserId(existing.UserId);
            return Unit.Value;
        }

        var reaction = new Reaction
        {
            TargetId = targetId,
            TargetType = targetType,
            UserId = userId,
            Content = request.Content,
            CreatedOn = DateTime.UtcNow
        };
        await reactionRepository.Add(reaction);

        var actor = await applicationUserRepository.FindById(userId);
        var actorName = actor?.Name ?? actor?.UserName ?? "Someone";

        if (targetType == ReactionTargetType.Event)
        {
            await NotifyEventOrganisers(targetId, userId, actorName);
        }
        else if (targetType == ReactionTargetType.Reaction)
        {
            await NotifyParentAuthor(targetId, userId, actorName);
        }

        await eventDispatcher.DispatchAsync(new ReactionAddedEvent(reaction));

        return Unit.Value;
    }

    private async Task NotifyEventOrganisers(Guid eventId, string userId, string actorName)
    {
        var evt = await eventRepository.GetById(eventId);
        if (evt == null) return;

        var organiserIds = evt.Organisers.Select(o => o.UserId)
            .Prepend(evt.CreatorId)
            .Where(id => id != userId)
            .Distinct(StringComparer.Ordinal);

        foreach (var organiserId in organiserIds)
        {
            await userNotifier.NotifyAsync(
                organiserId,
                "Nieuwe reactie",
                $"{actorName} heeft gereageerd op jouw evenement '{evt.Title}'.",
                $"/events/{evt.Id}",
                sendPush: true,
                type: NotificationType.Reactions);
        }
    }

    private async Task NotifyParentAuthor(Guid parentReactionId, string userId, string actorName)
    {
        var parentReaction = await reactionRepository.GetById(parentReactionId);
        if (parentReaction == null || parentReaction.UserId == userId) return;

        // Link to the event at the root of the thread, if there is one
        var (rootId, rootType) = await FindRoot(parentReactionId, ReactionTargetType.Reaction);
        var link = rootType == ReactionTargetType.Event ? $"/events/{rootId}" : null;

        await userNotifier.NotifyAsync(
            parentReaction.UserId,
            "Nieuw antwoord",
            $"{actorName} heeft geantwoord op je reactie.",
            link,
            sendPush: true,
                type: NotificationType.Reactions);
    }

    private async Task<(Guid Id, ReactionTargetType Type)> FindRoot(Guid targetId, ReactionTargetType targetType)
    {
        while (targetType == ReactionTargetType.Reaction)
        {
            var parent = await reactionRepository.GetById(targetId);
            if (parent == null) break;
            targetId = parent.TargetId;
            targetType = parent.TargetType;
        }

        return (targetId, targetType);
    }

    private async Task EnsureUserHasAccess(Guid targetId, ReactionTargetType targetType, string userId)
    {
        if (await reactionAccess.FindRoot(targetId, targetType) is null)
            throw new ArgumentException("Parent reaction not found");

        // Same rules as reading: the event's roles, the quotes feature and the quote's roles
        if (!await reactionAccess.CanSee(targetId, targetType, userId))
            throw new UnauthorizedAccessException("You don't have access to react to this.");
    }
}
