using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IProductWishRepository
{
    /// <summary>Wishes (all statuses when <paramref name="status"/> is null) with their votes, most votes first, then oldest first.</summary>
    Task<IList<ProductWishWithVotes>> GetAll(ProductWishStatus? status, string userId, int take);
    Task<ProductWishWithVotes?> GetById(Guid id, string userId);
    /// <summary>An open wish whose name matches case-insensitively, or null.</summary>
    Task<ProductWish?> FindOpenByName(string name);
    Task<int> CountOpenCreatedBy(string userId);
    /// <summary>Adds the wish and the creator's own vote in one transaction.</summary>
    Task Add(ProductWish wish);
    Task Delete(Guid id);
    /// <summary>Adds or removes the user's vote. Returns true when the user now has a vote.</summary>
    Task<bool> ToggleVote(Guid id, string userId);
    Task SetStatus(Guid id, ProductWishStatus status, DateTime changedOn);
    /// <summary>The creator and everyone who voted.</summary>
    Task<IList<string>> GetInterestedUserIds(Guid id);
}

public sealed record ProductWishWithVotes(ProductWish Wish, int VoteCount, bool HasVoted);
