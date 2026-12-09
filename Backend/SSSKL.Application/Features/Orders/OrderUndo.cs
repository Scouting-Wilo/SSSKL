using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders;

/// <summary>The rules for undoing and deleting orders without an admin.</summary>
public static class OrderUndo
{
    /// <summary>
    /// How long after placing an order the person who placed it can undo it, also for the other people on it.
    /// Clients offer the undo button for a shorter time; this leaves room for slow connections.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Whether <paramref name="userId"/> may undo <paramref name="order"/> at <paramref name="utcNow"/>: admins always,
    /// the person who placed it within <see cref="Window"/>, and the member it is for within
    /// <paramref name="selfDeleteWindow"/> (but at least <see cref="Window"/>).
    /// </summary>
    public static bool CanUndo(Order order, string? userId, bool isAdmin, DateTime utcNow, TimeSpan selfDeleteWindow)
    {
        if (isAdmin) return true;
        if (string.IsNullOrEmpty(userId)) return false;

        var age = utcNow - ToUtc(order.CreatedOn);
        if (string.Equals(order.User?.Id, userId, StringComparison.OrdinalIgnoreCase))
            return age <= (selfDeleteWindow > Window ? selfDeleteWindow : Window);
        return string.Equals(order.PlacedById, userId, StringComparison.OrdinalIgnoreCase) && age <= Window;
    }

    /// <summary>Whether the member an order is for can still delete it themselves.</summary>
    public static bool CanDeleteOwn(Order order, DateTime utcNow, TimeSpan selfDeleteWindow) =>
        utcNow - ToUtc(order.CreatedOn) <= (selfDeleteWindow > Window ? selfDeleteWindow : Window);

    internal static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
