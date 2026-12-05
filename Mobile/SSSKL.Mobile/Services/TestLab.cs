namespace SSSKL.Mobile.Services;

/// <summary>
/// Whether the app runs on a Firebase Test Lab device, such as Google Play's pre-launch report robot.
/// </summary>
public static class TestLab
{
    /// <summary>
    /// True on Test Lab devices (Android sets the <c>firebase.test.lab</c> system setting there). The
    /// pre-launch robot (androidx.test.tools.crawler) runs in the app's process with its own, older Material
    /// Components, so its classes clash with ours and crash the app in ways real devices never see.
    /// </summary>
    public static bool IsRunning()
    {
#if ANDROID
        try
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            return resolver is not null
                && Android.Provider.Settings.System.GetString(resolver, "firebase.test.lab") == "true";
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
