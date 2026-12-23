using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Notifications;

/// <summary>The notification types a user can turn push off for.</summary>
internal static class NotificationTypes
{
    private static readonly NotificationType[] ForEveryone =
    [
        NotificationType.Orders,
        NotificationType.LowBalance,
        NotificationType.SaldoTransfers,
        NotificationType.MonthlyStatement,
        NotificationType.NewEvents,
        NotificationType.EventReminders,
        NotificationType.EventPolls,
        NotificationType.Reactions,
        NotificationType.Quotes,
        NotificationType.Achievements
    ];

    /// <summary>General messages always push; low stock and admin alerts only concern admins.</summary>
    public static IReadOnlyList<NotificationType> ConfigurableFor(IEnumerable<string> roles) =>
        roles.Contains(Roles.Admin) ? [.. ForEveryone, NotificationType.LowStock, NotificationType.AdminAlerts] : ForEveryone;
}
