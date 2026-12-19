namespace SSSKL.Contracts.Repositories;

/// <summary>An order line for the Jaaroverzicht. <see cref="CreatedOn"/> is UTC.</summary>
public sealed record YearOrder(DateTime CreatedOn, Guid? ProductId, string ProductName, Guid? ProductImageId, int Amount, decimal Paid);

/// <summary>The quote with the most votes.</summary>
public sealed record YearQuote(Guid Id, string Text, int Votes);

/// <summary>The numbers behind a member's Jaaroverzicht and the "Dit jaar" statistics. Bounds are UTC, [from, to).</summary>
public interface IYearInReviewRepository
{
    /// <summary>The user's orders in the period.</summary>
    Task<IList<YearOrder>> GetOrders(string userId, DateTime fromUtc, DateTime toUtc);

    /// <summary>For every account that ordered in the period: the items it ordered (for the rank).</summary>
    Task<IList<int>> GetItemTotalsPerUser(DateTime fromUtc, DateTime toUtc);

    /// <summary>Events in the period, already started by <paramref name="nowUtc"/>, the user said yes to.</summary>
    Task<int> CountEventsAttended(string userId, DateTime fromUtc, DateTime toUtc, DateTime nowUtc);

    /// <summary>The user's own quote (as an author) said in the period with the most votes; null when none.</summary>
    Task<YearQuote?> GetBestQuote(string userId, DateTime fromUtc, DateTime toUtc);

    /// <summary>What the user topped up in the period (positive top-ups only, not charges).</summary>
    Task<decimal> GetTopUpTotal(string userId, DateTime fromUtc, DateTime toUtc);
}
