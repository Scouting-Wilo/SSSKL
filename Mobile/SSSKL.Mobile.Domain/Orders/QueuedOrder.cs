using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Domain.Orders;

/// <summary>
/// An order the Kassa couldn't send (no connection), kept on the device until it is sent. It keeps its
/// Idempotency-Key: every attempt sends the same key, so the API charges it once even when an earlier attempt
/// arrived after all.
/// </summary>
public sealed record QueuedOrder
{
    /// <summary>The Idempotency-Key of every attempt.</summary>
    public required string Key { get; init; }

    public required OrderSubmit Order { get; init; }

    /// <summary>What was ordered, e.g. "2× Bier, Cola".</summary>
    public string Description { get; init; } = "";

    /// <summary>The names of the people it was ordered for.</summary>
    public IReadOnlyList<string> People { get; init; } = [];

    /// <summary>The price the Kassa showed (the API computes the real one when the order arrives).</summary>
    public decimal Total { get; init; }

    /// <summary>When it was ordered.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>The API refused it (a 4xx, e.g. not enough saldo): the API's message. Not sent again automatically.</summary>
    public string? FailureMessage { get; init; }
}

/// <summary>The Kassa's data as last loaded, so it still works without a connection.</summary>
/// <param name="User">The signed-in user at the time.</param>
/// <param name="Data">The products and people.</param>
/// <param name="SavedAt">When it was loaded.</param>
public sealed record PosSnapshot(CurrentUser User, OrderInitialize Data, DateTimeOffset SavedAt);

/// <summary>Rules of the offline order queue.</summary>
public static class OrderQueuePolicy
{
    /// <summary>
    /// The API keeps an Idempotency-Key for 2 days. Older orders aren't sent automatically (a resend after the key
    /// expired could charge twice), but shown as "te oud" for someone to check.
    /// </summary>
    public static readonly TimeSpan MaxAutomaticAge = TimeSpan.FromHours(36);

    /// <summary>Waits between automatic attempts while the connection stays down; the last one repeats.</summary>
    public static readonly IReadOnlyList<TimeSpan> RetryDelays =
    [
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
    ];

    public static bool IsFailed(QueuedOrder order) => order.FailureMessage is not null;

    public static bool IsStale(QueuedOrder order, DateTimeOffset now) => !IsFailed(order) && now - order.CreatedAt > MaxAutomaticAge;

    /// <summary>Waiting to be sent automatically: not refused and not too old.</summary>
    public static bool IsPending(QueuedOrder order, DateTimeOffset now) => !IsFailed(order) && !IsStale(order, now);

    /// <summary>The wait before automatic attempt <paramref name="attempt"/> (0-based).</summary>
    public static TimeSpan RetryDelay(int attempt) => RetryDelays[Math.Clamp(attempt, 0, RetryDelays.Count - 1)];
}
