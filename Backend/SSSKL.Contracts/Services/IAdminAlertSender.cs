namespace SSSKL.Contracts.Services;

/// <summary>
/// Emails an admin about a sensitive change (a new admin, a large top-up, a deleted member, an admin's second factor removed).
/// Implemented by the SMTP email sender. <paramref name="message"/> is plain text; the sender encodes it.
/// </summary>
public interface IAdminAlertSender
{
    Task SendAdminAlertAsync(string email, string subject, string message);
}
