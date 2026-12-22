using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

/// <summary>Which entries to list. All filters are optional and combine with AND.</summary>
/// <param name="Category">The part of the action before the dot, e.g. <c>TopUp</c>.</param>
/// <param name="UserId">Entries done by or concerning this user.</param>
/// <param name="From">Inclusive, UTC.</param>
/// <param name="To">Exclusive, UTC.</param>
public sealed record AuditFilter(string? Category = null, string? UserId = null, DateTime? From = null, DateTime? To = null);

public interface IAuditRepository
{
    Task Create(AuditEntry entry);

    /// <summary>Newest first.</summary>
    Task<IList<AuditEntry>> GetPaged(AuditFilter filter, int skip, int take);
    Task<int> GetCount(AuditFilter filter);

    /// <summary>Per member (<see cref="AuditEntry.TargetUserId"/>), when <paramref name="action"/> last concerned them (UTC).</summary>
    Task<IDictionary<string, DateTime>> GetLatestByTargetUser(string action, IReadOnlyCollection<string> userIds);

    /// <summary>Deletes the entries created before <paramref name="cutoff"/> (UTC); returns how many. Only for data retention.</summary>
    Task<int> DeleteCreatedBefore(DateTime cutoff);
}
