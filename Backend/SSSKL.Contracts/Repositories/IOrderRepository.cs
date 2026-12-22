using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IOrderRepository
{
    Task<int> GetCount();
    Task<int> GetPersonalCount(string username);
    /// <summary>Every order placed at or after <paramref name="fromUtc"/> and before <paramref name="toUtc"/> (no bound when null), newest first, with user and product.</summary>
    public Task<IList<Order>> GetAllAsync(DateTime? fromUtc = null, DateTime? toUtc = null);
    public Task<IList<Order>> GetAll(int skip, int take);
    public Task<IList<Order>> GetPersonal(string username, int skip, int take);
    public Task<IList<Order>> GetPersonal(string username);
    /// <summary>The number of orders of the user placed at or after <paramref name="from"/>.</summary>
    public Task<int> GetPersonalCountSince(string userId, DateTime from);
    public Task<IEnumerable<Order>> GetLatest(int take = 10);
    /// <summary>
    /// Saves the orders and lowers saldo and tracked stock, in one transaction. Returns false, and saves nothing,
    /// when <see cref="OrderCreateOptions.RequestKey"/> was already stored (a concurrent retry of the same request).
    /// </summary>
    public Task<bool> CreateRange(IEnumerable<Order> orders, OrderCreateOptions? options = null);
    /// <summary>A stored idempotency key, or null.</summary>
    public Task<OrderRequestKey?> GetRequestKey(string key);
    public Task<Order> GetById(Guid id);
    public Task Delete(Guid id);
    /// <summary>The orders with these ids, with their user; unknown ids are left out.</summary>
    public Task<IList<Order>> GetByIds(IEnumerable<Guid> ids);
    /// <summary>A user's orders from <paramref name="from"/> on, without navigation properties.</summary>
    public Task<IList<Order>> GetPersonalSince(string userId, DateTime from);
    // SQL-side GROUP BY sum per user, optionally restricted to a set of user ids and/or an end date
    public Task<IList<OrderAggregate>> GetAmountAggregates(Guid productId, DateTime from, DateTime? to = null, IEnumerable<string>? userIds = null);
}
