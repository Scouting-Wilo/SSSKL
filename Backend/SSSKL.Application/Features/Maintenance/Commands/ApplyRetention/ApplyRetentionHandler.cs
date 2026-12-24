using System.Diagnostics;
using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Features.Events.Photos;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Telemetry;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Maintenance.Commands.ApplyRetention;

internal sealed partial class ApplyRetentionHandler(
    IGlobalSettingRepository settings,
    INotificationRepository notifications,
    IAuditRepository auditEntries,
    IDevicePushTokenRepository pushTokens,
    IApplicationUserRepository users,
    IEventPhotoRepository eventPhotos,
    IBlobStorageAgent blobs,
    UserManager<ApplicationUser> userManager,
    IAuditLog auditLog,
    ILogger<ApplyRetentionHandler> logger) : IRequestHandler<ApplyRetentionCommand, RetentionResult>
{
    /// <summary>Longer periods count as this, so the cutoff never runs before year 1.</summary>
    internal const int MaxDays = 36_500;

    public async ValueTask<RetentionResult> Handle(ApplyRetentionCommand request, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var periods = await RetentionSettings.Read(settings);

        // Independent: a failure in one must not skip the others. Null means the step failed.
        async Task<int?> Run(string kind, int days, Func<DateTime, Task<int>> delete)
        {
            if (days <= 0) return 0;
            try
            {
                var count = await delete(request.Now.AddDays(-Math.Min(days, MaxDays)));
                SssklTelemetry.RecordRetention(kind, count);
                return count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogStepFailed(logger, ex, kind);
                return null;
            }
        }

        int?[] counts =
        [
            await Run("notifications", periods.NotificationsDays, notifications.DeleteCreatedBefore),
            await Run("audit_entries", periods.AuditDays, auditEntries.DeleteCreatedBefore),
            await Run("push_tokens", periods.PushTokensDays, pushTokens.DeleteNotUpdatedSince),
            await Run("unconfirmed_accounts", periods.UnconfirmedAccountDays, DeleteUnconfirmedAccounts),
            await Run("event_photos", periods.EventPhotosDays, DeleteEventPhotos)
        ];
        var failed = Array.Exists(counts, count => count is null);
        var result = new RetentionResult(counts[0] ?? 0, counts[1] ?? 0, counts[2] ?? 0, counts[3] ?? 0, counts[4] ?? 0);

        LogDeleted(logger, result.Notifications, result.AuditEntries, result.PushTokens, result.UnconfirmedAccounts);
        SssklTelemetry.RecordJob("data_retention", failed ? "failed" : "completed", stopwatch.Elapsed);

        if (result.Total > 0)
        {
            await auditLog.RecordAsync(new AuditRecord(AuditActions.MaintenanceRetention, "Retention", TargetName: "Bewaartermijnen")
            {
                After = new
                {
                    notifications = result.Notifications,
                    auditEntries = result.AuditEntries,
                    pushTokens = result.PushTokens,
                    unconfirmedAccounts = result.UnconfirmedAccounts,
                    eventPhotos = result.EventPhotos
                }
            }, cancellationToken);
        }
        return result;
    }

    /// <summary>
    /// Through UserManager, so Identity's own rows (roles, logins, passkeys) go too. The query only returns accounts
    /// without history; one that can't be deleted is logged and skipped.
    /// </summary>
    private async Task<int> DeleteUnconfirmedAccounts(DateTime createdBefore)
    {
        var deleted = 0;
        foreach (var id in await users.GetUnconfirmedIdsWithoutHistory(createdBefore))
        {
            var user = await userManager.FindByIdAsync(id);
            // Confirmed in the meantime (or deleted by another instance).
            if (user is null || user.EmailConfirmed) continue;

            var outcome = await userManager.DeleteAsync(user);
            if (outcome.Succeeded)
            {
                deleted++;
            }
            else
            {
                LogAccountNotDeleted(logger, id, string.Join("; ", outcome.Errors.Select(e => e.Description)));
            }
        }
        return deleted;
    }

    /// <summary>Row first, then its files, so a photo never points at a missing file.</summary>
    private async Task<int> DeleteEventPhotos(DateTime createdBefore)
    {
        var photos = await eventPhotos.GetCreatedBefore(createdBefore);
        foreach (var photo in photos)
        {
            await eventPhotos.Delete(photo.Id);
            await EventPhotoAccess.DeleteBlobs(blobs, photo);
        }
        return photos.Count;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Data retention deleted {Notifications} notifications, {AuditEntries} audit entries, {PushTokens} push tokens and {UnconfirmedAccounts} unconfirmed accounts")]
    private static partial void LogDeleted(ILogger logger, int notifications, int auditEntries, int pushTokens, int unconfirmedAccounts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Data retention failed for {RetentionKind}")]
    private static partial void LogStepFailed(ILogger logger, Exception exception, string retentionKind);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Data retention could not delete unconfirmed account {UserId}: {Errors}")]
    private static partial void LogAccountNotDeleted(ILogger logger, string userId, string errors);
}
