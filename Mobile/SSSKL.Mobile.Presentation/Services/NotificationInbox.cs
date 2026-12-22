using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;

namespace SSSKL.Mobile.Presentation.Services;

/// <summary>
/// The unread notification count behind the Profiel tab badge and the Notificaties card on that tab. Singleton.
/// Refreshed at sign-in, on resume, on a push and when the profile or the notifications appear; marking
/// notifications read updates it straight away.
/// <see cref="ObservableObject.PropertyChanged"/> may be raised on any thread.
/// (Not "NotificationCenter": the iOS bindings have a NotificationCenter namespace, which breaks the iOS build.)
/// </summary>
public sealed partial class NotificationInbox(ISssklApi api, ILogger<NotificationInbox> logger) : ObservableObject
{
    /// <summary>Bumped by every local change, so a refresh that started before it can't undo it.</summary>
    private int _version;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BadgeText))]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial int UnreadCount { get; private set; }

    /// <summary>The tab badge: null hides it.</summary>
    public string? BadgeText => MoreMenu.BadgeText(UnreadCount);

    /// <summary>The line under "Notificaties" on the Profiel tab.</summary>
    public string Summary => Texts.UnreadNotifications(UnreadCount);

    /// <summary>Loads the count. Failures are logged and keep the last known count.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var version = Volatile.Read(ref _version);
        try
        {
            var count = await api.GetUnreadNotificationCountAsync(cancellationToken);
            if (version == Volatile.Read(ref _version))
            {
                UnreadCount = Math.Max(0, count);
            }
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Loading the unread notification count failed");
        }
    }

    /// <summary>One notification was marked read.</summary>
    public void MarkedRead()
    {
        Interlocked.Increment(ref _version);
        UnreadCount = Math.Max(0, UnreadCount - 1);
    }

    /// <summary>All notifications were marked read, or the user signed out.</summary>
    public void Clear()
    {
        Interlocked.Increment(ref _version);
        UnreadCount = 0;
    }
}
