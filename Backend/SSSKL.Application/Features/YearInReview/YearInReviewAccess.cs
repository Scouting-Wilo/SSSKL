using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.YearInReview;

/// <summary>
/// Which year a member may open now: the live review year (admins: always, as a preview). Switched off
/// (<see cref="AppFeatures.YearInReview"/>) nobody may, not even admins; the current year stays open for the
/// statistics page's "Dit jaar".
/// </summary>
internal sealed record YearInReviewWindow(int ReviewYear, DateOnly? LiveOn, bool IsOpen, bool IsAdmin, DateOnly Today)
{
    /// <summary>The member can open the review year now (admins always can).</summary>
    public bool Available => IsOpen || IsAdmin;

    public static async Task<YearInReviewWindow> GetAsync(
        IGlobalSettingRepository settings, IUserRoleProvider roles, IFeatureSwitches features, string userId, DateTime nowUtc)
    {
        var today = YearInReviewSchedule.Today(nowUtc);
        var liveOn = YearInReviewSchedule.ParseLiveOn((await settings.GetByKey(GlobalSettingsKeys.YearInReviewLiveOn))?.Value);
        var isAdmin = (await roles.GetRoles(userId)).Contains(Roles.Admin);
        // Not scheduled: admins preview the year that a go-live today would cover.
        var year = YearInReviewSchedule.ReviewYear(liveOn ?? today);
        if (!await features.IsEnabledAsync(AppFeatures.YearInReview))
            return new YearInReviewWindow(year, liveOn, false, false, today);
        return new YearInReviewWindow(year, liveOn, liveOn is { } day && YearInReviewSchedule.IsOpen(day, today), isAdmin, today);
    }
}
