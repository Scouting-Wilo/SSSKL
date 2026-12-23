using System.Text.Json.Serialization;

namespace SSSKL.Domain.Entities;

/// <summary>
/// What a notification is about. Users can turn push off per type (<see cref="NotificationPreference"/>),
/// except for <see cref="General"/> (admin messages, job results), which always pushes when asked to.
/// Stored as its number: never renumber.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<NotificationType>))]
public enum NotificationType
{
    General = 0,
    /// <summary>Someone ordered something for you.</summary>
    Orders = 1,
    Achievements = 2,
    /// <summary>Comments on your event and replies to your comments.</summary>
    Reactions = 3,
    Quotes = 4,
    /// <summary>
    /// A day before an event you said yes to or haven't answered, and when an event you said yes or maybe to
    /// moves, changes place or is called off.
    /// </summary>
    EventReminders = 5,
    /// <summary>Your saldo dropped below the threshold, and a weekly reminder while it is negative.</summary>
    LowBalance = 6,
    /// <summary>Admins: a product's stock dropped to the threshold.</summary>
    LowStock = 7,
    /// <summary>Admins: sensitive changes such as a new admin, a large top-up or a deleted member (also emailed).</summary>
    AdminAlerts = 8,
    /// <summary>A date poll you may answer opened, and a reminder a day before its deadline while you haven't answered.</summary>
    EventPolls = 9,
    /// <summary>Another member sent you saldo.</summary>
    SaldoTransfers = 10,
    /// <summary>A new event you may join was added.</summary>
    NewEvents = 11,
    /// <summary>On the 1st: last month's spending, top-ups and transfers, and your saldo.</summary>
    MonthlyStatement = 12
}
