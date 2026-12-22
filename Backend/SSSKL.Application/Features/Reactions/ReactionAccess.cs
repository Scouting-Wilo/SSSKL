using SSSKL.Application.Features.Events;
using SSSKL.Application.Features.Quotes;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Reactions;

/// <summary>
/// Who may read or write reactions: they follow what they hang under. Comments on a role-restricted event are only
/// for its roles, comments on quotes only for who may use the quotes feature and see that quote. While admins have
/// switched events or quotes off (<see cref="IFeatureSwitches"/>), the comments under them are hidden too.
/// </summary>
internal sealed class ReactionAccess(
    IReactionRepository reactionRepository,
    IEventRepository eventRepository,
    IQuoteRepository quoteRepository,
    IUserRoleProvider roleProvider,
    QuoteAccess quoteAccess,
    IFeatureSwitches features)
{
    /// <summary>The event, quote or announcement at the top of a thread (a reply is followed up to its root).</summary>
    public async Task<(Guid Id, ReactionTargetType Type)?> FindRoot(Guid targetId, ReactionTargetType targetType)
    {
        // Threads are a few levels deep; the bound only guards against a cycle.
        for (var depth = 0; targetType == ReactionTargetType.Reaction; depth++)
        {
            if (depth > 20) return null;
            var parent = await reactionRepository.GetById(targetId);
            if (parent == null) return null;
            targetId = parent.TargetId;
            targetType = parent.TargetType;
        }

        return (targetId, targetType);
    }

    /// <summary>Whether the user (null: signed out) may see the reactions under this target.</summary>
    public async Task<bool> CanSee(Guid targetId, ReactionTargetType targetType, string? userId)
    {
        if (await FindRoot(targetId, targetType) is not var (rootId, rootType))
            return false;

        switch (rootType)
        {
            case ReactionTargetType.Event:
            {
                if (!await features.IsEnabledAsync(AppFeatures.Events)) return false;
                var e = await eventRepository.GetById(rootId);
                if (e == null) return false;
                if (e.RequiredRoles.Count == 0) return true;
                var (roles, isAdmin) = await EventAccess.GetUserAccess(roleProvider, userId);
                return EventAccess.CanSee(e, roles, isAdmin);
            }
            case ReactionTargetType.Quote:
            {
                if (!await features.IsEnabledAsync(AppFeatures.Quotes)) return false;
                if (!await quoteAccess.UserHasAccess(userId)) return false;
                var quote = await quoteRepository.GetById(rootId);
                if (quote == null) return false;
                if (quote.VisibleToRoles.Count == 0) return true;
                if (userId == null) return false;
                var roles = await roleProvider.GetRoles(userId);
                return roles.Contains(Roles.Admin) || quote.VisibleToRoles.Any(r => roles.Contains(r.Name!));
            }
            default:
                return true;
        }
    }

    /// <summary>
    /// What a user's timeline leaves out: restricted events and quotes they may not see, all quotes when they may not
    /// use quotes, and everything under a feature admins switched off.
    /// </summary>
    public async Task<(IReadOnlyCollection<Guid> HiddenRootIds, bool HideQuotes, bool HideEvents)> GetTimelineFilter(string? userId)
    {
        var disabled = await features.GetDisabledAsync();
        var (roles, isAdmin) = await EventAccess.GetUserAccess(roleProvider, userId);

        var hideEvents = disabled.Contains(AppFeatures.Events);
        var hidden = hideEvents ? new List<Guid>() : new List<Guid>(await eventRepository.GetHiddenIds(roles, isAdmin));

        var hideQuotes = disabled.Contains(AppFeatures.Quotes) || !await quoteAccess.UserHasAccess(userId);
        if (!hideQuotes)
            hidden.AddRange(await quoteRepository.GetHiddenIds(roles, isAdmin));

        return (hidden, hideQuotes, hideEvents);
    }
}
