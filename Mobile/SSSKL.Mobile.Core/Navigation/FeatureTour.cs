using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Navigation;

/// <summary>When the app opens "Ontdek SSSKL" by itself: once, for members (not kiosks) who haven't seen it.</summary>
public static class FeatureTour
{
    public static bool ShouldOpen(CurrentUser? user) =>
        user is { FeatureTourPending: true }
        && user.IsInRole(RoleNames.User)
        && !user.IsInRole(RoleNames.Kiosk);
}
