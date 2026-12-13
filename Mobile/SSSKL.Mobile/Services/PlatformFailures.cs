namespace SSSKL.Mobile.Services;

/// <summary>
/// The exceptions a platform API throws when it refuses a call (a launcher's shortcut rate limit, a storage error):
/// Java exceptions on Android, Objective-C exceptions and NSErrors on iOS, and .NET's own
/// <see cref="InvalidOperationException"/>. Used in exception filters around optional platform features, so that
/// programming errors (null references, bad arguments on our side) still surface.
/// </summary>
internal static class PlatformFailures
{
    public static bool IsPlatformFailure(Exception ex) => ex is InvalidOperationException
#if ANDROID
        or Java.Lang.Exception
#elif IOS
        or ObjCRuntime.ObjCException or Foundation.NSErrorException
#endif
        ;
}
