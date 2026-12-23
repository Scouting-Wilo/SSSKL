using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IGiftDrawRepository
{
    /// <summary>The newest draws with their creator and participants (each with <c>User</c>).</summary>
    Task<IList<GiftDrawWithParticipants>> GetAll(int take);
    Task<GiftDrawWithParticipants?> GetById(Guid id);
    /// <summary>Adds the draw, and the creator as participant when <paramref name="creatorJoins"/>.</summary>
    Task Add(GiftDraw draw, bool creatorJoins);
    Task Update(Guid id, string name, string? description, decimal? budget, DateOnly? exchangeOn);
    Task Delete(Guid id);
    /// <summary>
    /// Adds the member while the draw hasn't been drawn. False when they already take part.
    /// Throws <see cref="Domain.Exceptions.ConflictException"/> when the draw happened in the meantime.
    /// </summary>
    Task<bool> AddParticipant(Guid drawId, string userId);
    /// <summary>Removes the member while the draw hasn't been drawn. False when nothing was removed.</summary>
    Task<bool> RemoveParticipant(Guid drawId, string userId);
    Task SetWishlist(Guid drawId, string userId, string? wishlist);
    /// <summary>
    /// Stores who drew whom (giver → recipient) and marks the draw drawn, in one transaction. False when the draw
    /// was drawn already or its participants are no longer exactly the givers.
    /// </summary>
    Task<bool> SaveDraw(Guid drawId, IReadOnlyDictionary<string, string> recipients, DateTime drawnOn);
    /// <summary>Forgets who drew whom, so members can join and leave again.</summary>
    Task ResetDraw(Guid drawId);
}

public sealed record GiftDrawWithParticipants(GiftDraw Draw, IList<GiftDrawParticipant> Participants);
