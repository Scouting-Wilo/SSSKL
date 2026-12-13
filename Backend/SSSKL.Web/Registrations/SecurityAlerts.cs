using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Web.Registrations;

/// <summary>Sends <see cref="ISecurityAlertSender"/> emails from the identity endpoints, best effort.</summary>
internal static class SecurityAlerts
{
    /// <summary>
    /// Emails <paramref name="email"/> (the user's address when null). A failure is logged and swallowed:
    /// the change itself has already succeeded and must not be reported as failed.
    /// </summary>
    public static async Task SendAsync(IServiceProvider sp, ApplicationUser user, SecurityAlert alert, string? email = null)
    {
        var to = email ?? user.Email;
        if (string.IsNullOrWhiteSpace(to)) return;

        try
        {
            await sp.GetRequiredService<ISecurityAlertSender>().SendSecurityAlertAsync(user, to, alert);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Which alert stays out of the log: it says what happened to the account (CodeQL flags it as private).
            sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SecurityAlerts))
                .LogError(ex, "Sending a security alert email failed");
        }
    }

    /// <summary>
    /// Alerts every admin (<see cref="IAdminAlerts"/>) when <paramref name="user"/> is an admin who just lost a second factor;
    /// for <see cref="AdminSecondFactorChange.LastPasskeyRemoved"/> only when no passkey is left. Best effort, like <see cref="SendAsync"/>.
    /// </summary>
    public static async Task AlertAdminsIfAdminAsync(IServiceProvider sp, UserManager<ApplicationUser> userManager,
        ApplicationUser user, AdminSecondFactorChange change)
    {
        try
        {
            if (!await userManager.IsInRoleAsync(user, Roles.Admin)) return;
            if (change == AdminSecondFactorChange.LastPasskeyRemoved && (await userManager.GetPasskeysAsync(user)).Count > 0) return;
            await sp.GetRequiredService<IAdminAlerts>().AdminSecondFactorRemovedAsync(user.Id, user.UserName, change);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SecurityAlerts))
                .LogError(ex, "Alerting the admins about a removed second factor failed");
        }
    }
}
