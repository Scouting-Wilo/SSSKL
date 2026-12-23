using SSSKL.Mobile.Core.Services;

namespace SSSKL.Mobile.Core.Security;

/// <summary>The phone's own check (Face ID, Touch ID, fingerprint or the screen lock's code).</summary>
public interface IDeviceAuthenticator
{
    /// <summary>Whether the phone can check who holds it: it has a screen lock (and, on Android, is 9 or newer).</summary>
    Task<bool> IsAvailableAsync();

    /// <summary>Shows the system prompt; false when it was cancelled or failed.</summary>
    Task<bool> AuthenticateAsync(string reason);
}

/// <summary>
/// The opt-in app lock ("App vergrendelen"): when it is on, the signed-in app asks for Face ID, a fingerprint or the
/// phone's code on start and when it comes back after <see cref="GracePeriod"/> or longer in the background. The
/// choice is per phone (<see cref="ISettingsStore"/>). Singleton; the app's lifecycle calls
/// <see cref="LockOnStart"/>, <see cref="Backgrounded"/> and <see cref="Resumed"/>, and shows the lock screen while
/// <see cref="IsLocked"/>.
/// </summary>
public sealed class AppLock(ISettingsStore store, IDeviceAuthenticator authenticator, TimeProvider time)
{
    public const string EnabledStoreKey = "app_lock";

    /// <summary>Back within this time: no new check (switching to a message app and back).</summary>
    public static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(5);

    private DateTimeOffset? _backgroundedAt;

    public bool IsEnabled => store.Get(EnabledStoreKey) == "on";

    public bool IsLocked { get; private set; }

    public Task<bool> IsAvailableAsync() => authenticator.IsAvailableAsync();

    /// <summary>Turns the lock on (after a successful check, so nobody locks themselves out) or off.</summary>
    /// <returns>Whether the setting is now as asked.</returns>
    public async Task<bool> SetEnabledAsync(bool enabled, string reason)
    {
        if (enabled == IsEnabled)
        {
            return true;
        }
        if (!enabled)
        {
            store.Remove(EnabledStoreKey);
            return true;
        }
        if (!await authenticator.IsAvailableAsync() || !await authenticator.AuthenticateAsync(reason))
        {
            return false;
        }
        store.Set(EnabledStoreKey, "on");
        return true;
    }

    /// <summary>The app starts signed in: locked when the lock is on.</summary>
    public bool LockOnStart()
    {
        _backgroundedAt = null;
        IsLocked = IsLocked || IsEnabled;
        return IsLocked;
    }

    public void Backgrounded() => _backgroundedAt = time.GetUtcNow();

    /// <summary>The app is back in front: locked when the lock is on and it was away for the grace period or longer.</summary>
    public bool Resumed()
    {
        var since = _backgroundedAt;
        _backgroundedAt = null;
        if (IsEnabled && since is { } at && time.GetUtcNow() - at >= GracePeriod)
        {
            IsLocked = true;
        }
        return IsLocked;
    }

    /// <summary>Asks the phone; unlocks on success. A phone without a screen lock any more can't check, so it unlocks.</summary>
    public async Task<bool> UnlockAsync(string reason)
    {
        if (!IsLocked)
        {
            return true;
        }
        if (!await authenticator.IsAvailableAsync() || await authenticator.AuthenticateAsync(reason))
        {
            IsLocked = false;
        }
        return !IsLocked;
    }

    /// <summary>Signed out: nothing to protect.</summary>
    public void Reset()
    {
        IsLocked = false;
        _backgroundedAt = null;
    }
}
