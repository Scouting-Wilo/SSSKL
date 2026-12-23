using System.Globalization;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Maintenance;

/// <summary>The retention periods in days, from the global settings. 0 keeps the records forever.</summary>
public sealed record RetentionPeriods(int NotificationsDays, int AuditDays, int PushTokensDays, int UnconfirmedAccountDays,
    int EventPhotosDays = 0);

public static class RetentionSettings
{
    public static async Task<RetentionPeriods> Read(IGlobalSettingRepository settings) => new(
        await Days(settings, GlobalSettingsKeys.RetentionNotificationsDays, GlobalSettingsKeys.DefaultRetentionNotificationsDays),
        await Days(settings, GlobalSettingsKeys.RetentionAuditDays, GlobalSettingsKeys.DefaultRetentionAuditDays),
        await Days(settings, GlobalSettingsKeys.RetentionPushTokensDays, GlobalSettingsKeys.DefaultRetentionPushTokensDays),
        await Days(settings, GlobalSettingsKeys.RetentionUnconfirmedAccountDays, GlobalSettingsKeys.DefaultRetentionUnconfirmedAccountDays),
        await Days(settings, GlobalSettingsKeys.RetentionEventPhotosDays, GlobalSettingsKeys.DefaultRetentionEventPhotosDays));

    /// <summary>The setting as whole days; the default when it is unset, not a number or negative.</summary>
    internal static async Task<int> Days(IGlobalSettingRepository settings, string key, int fallback)
    {
        var value = (await settings.GetByKey(key))?.Value;
        return int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : fallback;
    }
}
