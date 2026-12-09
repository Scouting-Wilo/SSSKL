using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Services;

/// <summary>
/// Emails a member when something about how they sign in changed, so they notice when it wasn't them.
/// Implemented by the SMTP email sender.
/// </summary>
public interface ISecurityAlertSender
{
    Task SendSecurityAlertAsync(ApplicationUser user, string email, SecurityAlert alert);
}

public enum SecurityAlert
{
    PasswordChanged,
    PasswordReset,
    /// <summary>Sent to the old address after the email address was changed.</summary>
    EmailChanged,
    TwoFactorEnabled,
    TwoFactorDisabled,
    RecoveryCodesReset,
    PasskeyAdded,
    PasskeyRemoved,
    SignedOutEverywhere
}
