using Android.App;
using Android.Content;
using Android.Hardware.Biometrics;
using Android.OS;

namespace SSSKL.Mobile.Services;

public sealed partial class DeviceAuthenticator
{
    // BiometricPrompt with the screen lock as the fallback (Android 10+, where the screen lock can be the fallback); the phone must have a screen lock.
    private static partial bool IsAvailablePlatform()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            return false;
        }
        var keyguard = Platform.AppContext.GetSystemService(Context.KeyguardService) as KeyguardManager;
        return keyguard?.IsDeviceSecure == true;
    }

    private static partial Task<bool> AuthenticatePlatformAsync(string reason)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) || Platform.CurrentActivity is not { } activity)
        {
            return Task.FromResult(false);
        }
        var builder = new BiometricPrompt.Builder(activity).SetTitle(reason);
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            builder.SetAllowedAuthenticators((int)(BiometricManagerAuthenticators.BiometricWeak | BiometricManagerAuthenticators.DeviceCredential));
        }
        else
        {
#pragma warning disable CA1422 // The way to allow the screen lock before Android 11.
            builder.SetDeviceCredentialAllowed(true);
#pragma warning restore CA1422
        }
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        builder.Build().Authenticate(new CancellationSignal(), activity.MainExecutor!, new Callback(done));
        return done.Task;
    }

    private sealed class Callback(TaskCompletionSource<bool> done) : BiometricPrompt.AuthenticationCallback
    {
        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? result) => done.TrySetResult(true);

        // Cancelled, locked out or no longer possible. A single failed attempt (OnAuthenticationFailed) keeps the prompt open.
        public override void OnAuthenticationError(BiometricErrorCode errorCode, Java.Lang.ICharSequence? errString) => done.TrySetResult(false);
    }
}
