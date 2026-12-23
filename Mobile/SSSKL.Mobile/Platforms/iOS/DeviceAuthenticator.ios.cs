using LocalAuthentication;

namespace SSSKL.Mobile.Services;

public sealed partial class DeviceAuthenticator
{
    // DeviceOwnerAuthentication: Face ID or Touch ID, with the phone's code as the fallback.
    private static partial bool IsAvailablePlatform()
    {
        using var context = new LAContext();
        return context.CanEvaluatePolicy(LAPolicy.DeviceOwnerAuthentication, out _);
    }

    private static partial Task<bool> AuthenticatePlatformAsync(string reason)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = new LAContext();
        if (!context.CanEvaluatePolicy(LAPolicy.DeviceOwnerAuthentication, out _))
        {
            context.Dispose();
            return Task.FromResult(false);
        }
        context.EvaluatePolicy(LAPolicy.DeviceOwnerAuthentication, reason, (success, _) =>
        {
            done.TrySetResult(success);
            context.Dispose();
        });
        return done.Task;
    }
}
