using SSSKL.Contracts.Services;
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
}
