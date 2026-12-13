namespace SSSKL.Application.Shared;

/// <summary>
/// Alerts every admin (the actor included, so the owner of a stolen account sees it) about sensitive changes:
/// an in-app notification, a push of type <see cref="Domain.Entities.NotificationType.AdminAlerts"/> (admins can mute it)
/// and an email, which always goes. The messages name the actor (the signed-in user) and the target.
/// Best effort like the audit log: the change already happened, so a failure is logged and never thrown.
/// </summary>
public interface IAdminAlerts
{
    /// <summary>A member was given the Admin role.</summary>
    Task AdminRoleGrantedAsync(string targetUserId, string? targetUserName, CancellationToken cancellationToken = default);

    /// <summary>A top-up was booked; alerts only when its size is above the <c>LargeTopUpAlertThreshold</c> setting.</summary>
    Task TopUpBookedAsync(string targetUserId, string? targetUserName, decimal amount, CancellationToken cancellationToken = default);

    /// <summary>A member sent saldo to another; alerts only above the <c>LargeTopUpAlertThreshold</c> setting.</summary>
    Task SaldoTransferredAsync(string? senderName, string? recipientName, decimal amount, CancellationToken cancellationToken = default);

    /// <summary>A member was deleted, by an admin or by themselves.</summary>
    Task MemberDeletedAsync(string targetUserId, string? targetUserName, CancellationToken cancellationToken = default);

    /// <summary>An admin lost a second factor: 2FA turned off, or their last passkey removed.</summary>
    Task AdminSecondFactorRemovedAsync(string targetUserId, string? targetUserName, AdminSecondFactorChange change,
        CancellationToken cancellationToken = default);
}

public enum AdminSecondFactorChange
{
    TwoFactorDisabled,
    LastPasskeyRemoved
}
