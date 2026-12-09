using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IOrderCorrectionRepository
{
    Task Create(OrderCorrection correction);

    /// <summary>The request with its user; throws <c>NotFoundException</c> when it doesn't exist.</summary>
    Task<OrderCorrection> GetById(Guid id);

    /// <summary>Newest first, with their users; all statuses when <paramref name="status"/> is null.</summary>
    Task<IList<OrderCorrection>> GetPaged(OrderCorrectionStatus? status, int skip, int take);
    Task<int> GetCount(OrderCorrectionStatus? status);

    /// <summary>The latest request per order for these orders.</summary>
    Task<IDictionary<Guid, OrderCorrectionStatus>> GetLatestStatusByOrderIds(IEnumerable<Guid> orderIds);

    /// <summary>
    /// Marks a pending request as approved or rejected. Returns false when it was no longer pending
    /// (another admin was first), so the caller doesn't act twice.
    /// </summary>
    Task<bool> Resolve(Guid id, OrderCorrectionStatus status, string handledById, string? note, DateTime handledOn);
}
