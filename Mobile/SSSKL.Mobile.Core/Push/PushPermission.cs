namespace SSSKL.Mobile.Core.Push;

/// <summary>Whether the app may show notifications on this device.</summary>
public enum PushPermission
{
    /// <summary>The app hasn't asked yet.</summary>
    NotAsked,

    /// <summary>Notifications are allowed.</summary>
    Allowed,

    /// <summary>Refused, or turned off in the system settings: only the settings can change it.</summary>
    Blocked
}
