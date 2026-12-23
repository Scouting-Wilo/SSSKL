using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Security;

namespace SSSKL.Mobile.Services;

/// <summary>
/// The phone's own check for the app lock: LocalAuthentication on iOS (Face ID or Touch ID, falling back to the
/// code), BiometricPrompt on Android 9+ (a fingerprint or face, or the screen lock's PIN, pattern or password).
/// </summary>
public sealed partial class DeviceAuthenticator(ILogger<DeviceAuthenticator> logger) : IDeviceAuthenticator
{
    public Task<bool> IsAvailableAsync()
    {
        try
        {
            return Task.FromResult(IsAvailablePlatform());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Platform exceptions (Java, NSError wrappers) have no common type here.
            logger.LogWarning(ex, "Checking the device lock failed");
            return Task.FromResult(false);
        }
    }

    public async Task<bool> AuthenticateAsync(string reason)
    {
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(() => AuthenticatePlatformAsync(reason));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Whatever the platform throws counts as "not confirmed": the lock stays.
            logger.LogWarning(ex, "The device check failed");
            return false;
        }
    }

    private static partial bool IsAvailablePlatform();

    private static partial Task<bool> AuthenticatePlatformAsync(string reason);
}
