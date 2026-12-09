namespace SSSKL.Mobile.Controls;

/// <summary>
/// The system's reduce-motion setting: iOS "Reduce Motion", Android "Remove animations" (animator duration
/// scale 0). Decorative animations such as <see cref="ListAnimation"/> are skipped while it is on.
/// </summary>
public static class ReducedMotion
{
    public static bool IsOn
    {
        get
        {
#if IOS
            return UIKit.UIAccessibility.IsReduceMotionEnabled;
#elif ANDROID
            try
            {
                var resolver = Android.App.Application.Context.ContentResolver;
                return resolver is not null
                    && Android.Provider.Settings.Global.GetFloat(resolver, Android.Provider.Settings.Global.AnimatorDurationScale, 1f) == 0f;
            }
            catch (Java.Lang.Exception)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }
}
