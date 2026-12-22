using SSSKL.Mobile.Core.Api;

using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// How a page shows a failed load: with nothing on screen yet, an inline error state with a retry button
/// (the page's <c>HasLoadError</c>); with data already shown (a failed refresh), a short toast that keeps the data.
/// No modal alerts for loads.
/// </summary>
public static class LoadFailure
{
    /// <summary>The failures a load expects (API errors, no connection, time-outs, bad JSON): shown, not crashed on.</summary>
    public static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;

    /// <summary>Tells the user that a load failed, with a toast when the page still has data to show.</summary>
    /// <returns>Whether the page should show its inline error state.</returns>
    public static async Task<bool> ReportAsync(IUserDialogs dialogs, IHaptics? haptics, bool hasData)
    {
        haptics?.Error();
        if (hasData)
        {
            await dialogs.ToastAsync(Texts.RefreshFailed);
            return false;
        }
        return true;
    }
}
