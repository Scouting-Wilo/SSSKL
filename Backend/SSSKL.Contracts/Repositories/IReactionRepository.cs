using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IReactionRepository
{
    Task<Reaction?> GetById(Guid id);
    Task<Reaction?> Find(Guid targetId, ReactionTargetType targetType, string userId, string content);
    // Includes User and ProfileImage, ordered by CreatedOn
    Task<IList<Reaction>> GetByTargets(ReactionTargetType targetType, IEnumerable<Guid> targetIds);
    /// <summary>
    /// The newest reactions, leaving out those on <paramref name="hiddenRootIds"/> (events or quotes the reader may
    /// not see), on any quote when <paramref name="hideQuotes"/> and on any event when <paramref name="hideEvents"/>,
    /// replies to them included.
    /// </summary>
    Task<IList<Reaction>> GetTimeline(int skip, int take, IReadOnlyCollection<Guid> hiddenRootIds, bool hideQuotes, bool hideEvents = false);
    Task<int> CountByTarget(ReactionTargetType targetType, Guid targetId);
    Task<IDictionary<Guid, int>> CountByTargets(ReactionTargetType targetType, IEnumerable<Guid> targetIds);
    Task Add(Reaction reaction);
    Task Delete(Reaction reaction);
    // Deletes the reaction and all nested replies; returns the ids of the users whose reactions were removed
    Task<ISet<string>> DeleteWithReplies(Guid id);
}
