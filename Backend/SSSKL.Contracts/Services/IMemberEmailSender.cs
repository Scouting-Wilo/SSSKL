namespace SSSKL.Contracts.Services;

/// <summary>
/// Emails a member about their own account (for now: that an admin approved it). Implemented by the SMTP email
/// sender. <paramref name="message"/> is plain text, which the sender encodes; <paramref name="path"/> is a page of the
/// site (such as <c>/pos</c>) the email's button opens, or null for no button.
/// </summary>
public interface IMemberEmailSender
{
    Task SendMemberEmailAsync(string email, string subject, string message, string? path = null, string? buttonText = null);
}
