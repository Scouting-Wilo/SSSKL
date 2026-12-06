namespace SSSKL.Contracts.Services;

/// <summary>
/// Push to the mobile app's devices: FCM on Android, APNs on iOS. A platform without credentials is skipped,
/// so the API runs without them. Failures are logged, never thrown.
/// </summary>
public interface INativePushService
{
    Task SendNotificationAsync(string userId, string title, string message, string? url = null);
}
