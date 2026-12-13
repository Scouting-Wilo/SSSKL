using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One row of Kassa's queue sheet: an order that waits for a connection, is too old to send, or failed.</summary>
public sealed class QueuedOrderItemViewModel(QueuedOrder order, DateTimeOffset now)
{
    public string Key => order.Key;

    /// <summary>E.g. "2× Bier · € 3,00".</summary>
    public string Title { get; } = $"{order.Description} · {Display.Money(order.Total)}";

    /// <summary>E.g. "voor Jan, Piet · 14:32" (the date too when it isn't today).</summary>
    public string Subtitle { get; } = Texts.QueuedFor(string.Join(", ", order.People), TimeText(order.CreatedAt, now));

    public bool IsFailed { get; } = OrderQueuePolicy.IsFailed(order);

    /// <summary>Older than <see cref="OrderQueuePolicy.MaxAutomaticAge"/>: only sent by hand.</summary>
    public bool IsStale { get; } = OrderQueuePolicy.IsStale(order, now);

    /// <summary>The API's message for a refused order, or "te oud" for a stale one; null while it waits.</summary>
    public string? Status => IsFailed ? $"{Texts.QueueFailedSection}: {order.FailureMessage}" : IsStale ? Texts.QueueStale : null;

    public bool HasStatus => Status is not null;

    /// <summary>Refused and stale orders get a "send again" button; waiting ones go by themselves.</summary>
    public bool CanRetry => IsFailed || IsStale;

    /// <summary>What a screen reader says for the row.</summary>
    public string Description => Status is null ? $"{Title}, {Subtitle}" : $"{Title}, {Subtitle}, {Status}";

    private static string TimeText(DateTimeOffset createdAt, DateTimeOffset now)
    {
        var local = Display.ToLocal(createdAt.UtcDateTime);
        return local.Date == Display.ToLocal(now.UtcDateTime).Date
            ? local.ToString("HH:mm", Display.Dutch)
            : local.ToString("d MMM HH:mm", Display.Dutch);
    }
}
