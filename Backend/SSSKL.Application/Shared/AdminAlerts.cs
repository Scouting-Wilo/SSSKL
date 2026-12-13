using System.Globalization;
using Microsoft.Extensions.Logging;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

internal sealed class AdminAlerts(
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IGlobalSettingRepository settings,
    IUserNotifier userNotifier,
    IAdminAlertSender emailSender,
    ICurrentActor currentActor,
    ILogger<AdminAlerts> logger) : IAdminAlerts
{
    /// <summary>The audit log page: the alerts' changes are recorded there (the page has no filter in its URL).</summary>
    internal const string Link = "/admin/audit";

    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    public Task AdminRoleGrantedAsync(string targetUserId, string? targetUserName, CancellationToken cancellationToken = default) =>
        SendAsync("Nieuwe beheerder", $"{Actor()} heeft {Name(targetUserName)} beheerder gemaakt.", cancellationToken);

    public async Task TopUpBookedAsync(string targetUserId, string? targetUserName, decimal amount, CancellationToken cancellationToken = default)
    {
        try
        {
            var threshold = await GetThreshold();
            if (threshold is not > 0 || Math.Abs(amount) <= threshold) return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Reading the large top-up alert threshold failed");
            return;
        }

        var change = amount >= 0 ? "opgewaardeerd" : "verlaagd";
        await SendAsync("Grote opwaardering",
            $"{Actor()} heeft het saldo van {Name(targetUserName)} met {Math.Abs(amount).ToString("C", Dutch)} {change}.",
            cancellationToken);
    }

    public async Task SaldoTransferredAsync(string? senderName, string? recipientName, decimal amount,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var threshold = await GetThreshold();
            if (threshold is not > 0 || amount <= threshold) return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Reading the large top-up alert threshold failed");
            return;
        }

        await SendAsync("Grote overboeking",
            $"{Name(senderName)} heeft {amount.ToString("C", Dutch)} saldo naar {Name(recipientName)} gestuurd.",
            cancellationToken);
    }

    public Task MemberDeletedAsync(string targetUserId, string? targetUserName, CancellationToken cancellationToken = default) =>
        SendAsync("Account verwijderd",
            IsActor(targetUserId)
                ? $"{Name(targetUserName)} heeft het eigen account verwijderd."
                : $"{Actor()} heeft het account van {Name(targetUserName)} verwijderd.",
            cancellationToken);

    public Task AdminSecondFactorRemovedAsync(string targetUserId, string? targetUserName, AdminSecondFactorChange change,
        CancellationToken cancellationToken = default)
    {
        var (title, what) = change switch
        {
            AdminSecondFactorChange.TwoFactorDisabled => ("Tweestapsverificatie uitgezet", "tweestapsverificatie uitgezet"),
            _ => ("Laatste passkey verwijderd", "de laatste passkey verwijderd")
        };
        var message = IsActor(targetUserId)
            ? $"Beheerder {Name(targetUserName)} heeft {what}."
            : $"{Actor()} heeft {what} bij beheerder {Name(targetUserName)}.";
        return SendAsync(title, message, cancellationToken);
    }

    /// <summary>
    /// Null when the alert is off (0 or an empty value); the default when the setting is missing.
    /// A value that isn't a number keeps the default, so a typo never silently turns the alert off.
    /// </summary>
    internal async Task<decimal?> GetThreshold()
    {
        var setting = await settings.GetByKey(GlobalSettingsKeys.LargeTopUpAlertThreshold);
        if (setting is null) return GlobalSettingsKeys.DefaultLargeTopUpAlertThreshold;
        if (string.IsNullOrWhiteSpace(setting.Value)) return null;
        if (!PushWarnings.TryParseDecimal(setting.Value, out var threshold)) return GlobalSettingsKeys.DefaultLargeTopUpAlertThreshold;
        return threshold > 0 ? threshold : null;
    }

    private async Task SendAsync(string title, string message, CancellationToken cancellationToken)
    {
        IList<ApplicationUser> admins;
        try
        {
            var adminIds = await roleRepository.GetUserIdsInRoles([Roles.Admin]);
            if (adminIds.Count == 0) return;
            admins = await userRepository.GetByIds(adminIds);
            if (admins.Count == 0) return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Finding the admins for an admin alert failed");
            return;
        }

        try
        {
            await userNotifier.NotifyManyAsync(admins.Select(a => a.Id), title, message, Link, sendPush: true,
                type: NotificationType.AdminAlerts);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending the admin alert notification failed");
        }

        foreach (var admin in admins.Where(a => !string.IsNullOrWhiteSpace(a.Email)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await emailSender.SendAdminAlertAsync(admin.Email!, title, message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The address stays out of the log: it's personal data.
                logger.LogError(ex, "Emailing an admin alert failed");
            }
        }
    }

    private bool IsActor(string targetUserId) =>
        currentActor.UserId is { } actorId && string.Equals(actorId, targetUserId, StringComparison.Ordinal);

    private string Actor() => Name(currentActor.UserName);

    private static string Name(string? userName) => string.IsNullOrWhiteSpace(userName) ? "Onbekend" : userName;
}
