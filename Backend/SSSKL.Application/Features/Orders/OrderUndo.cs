using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders;

/// <summary>The rules for undoing an order right after it was placed.</summary>
public static class OrderUndo
{
    /// <summary>
    /// How long after placing an order the person who placed it can undo it, also for the other people on it.
    /// Clients offer the undo button for a shorter time; this leaves room for slow connections.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

    /// <summary>Whether <paramref name="userId"/> may undo <paramref name="order"/> at <paramref name="utcNow"/>.</summary>
    public static bool CanUndo(Order order, string userId, bool isAdmin, DateTime utcNow)
    {
        if (isAdmin) return true;
        if (string.Equals(order.User?.Id, userId, StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(order.PlacedById, userId, StringComparison.OrdinalIgnoreCase)
               && utcNow - ToUtc(order.CreatedOn) <= Window;
    }

    private static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
