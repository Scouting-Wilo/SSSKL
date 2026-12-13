using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IQuoteRepository
{
    Task<(IEnumerable<Quote> Items, int TotalCount)> GetAll(int skip = 0, int take = 15, IList<string>? userRoles = null, bool isAdmin = false, string? targetUserId = null);
    Task<Quote?> GetById(Guid id);
    Task Add(Quote quote);
    Task Update(Quote quote);
    Task Delete(Guid id);
    Task<IDictionary<Guid, QuoteVoteSummary>> GetVoteSummaries(IEnumerable<Guid> quoteIds, string? userId);
    Task<QuoteVote?> GetVote(Guid quoteId, string userId);
    Task AddVote(QuoteVote vote);
    Task DeleteVote(QuoteVote vote);
    Task<IList<string>> GetAuthorUserIds(Guid quoteId);
    /// <summary>Quotes visible to the user whose text contains <paramref name="term"/> (case-insensitive), newest first. No related data loaded.</summary>
    Task<IList<Quote>> Search(string term, int take, IList<string>? userRoles, bool isAdmin);
    /// <summary>Ids of the role-restricted quotes a user with these roles may not see (none for admins).</summary>
    Task<IList<Guid>> GetHiddenIds(IList<string>? userRoles, bool isAdmin);
}

public record QuoteVoteSummary(int Count, bool HasVoted);
