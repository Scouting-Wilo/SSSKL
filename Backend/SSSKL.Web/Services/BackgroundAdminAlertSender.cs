using SSSKL.Contracts.Services;
using SSSKL.Infrastructure.Services;

namespace SSSKL.Web.Services;

/// <summary>
/// Emails admin alerts after the response through <see cref="BackgroundWorkQueue"/>, with the SMTP sender, so a
/// large top-up or a deleted member doesn't wait for one email per admin.
/// </summary>
public sealed partial class BackgroundAdminAlertSender(
    BackgroundWorkQueue queue,
    ILogger<BackgroundAdminAlertSender> logger) : IAdminAlertSender
{
    public Task SendAdminAlertAsync(string email, string subject, string message)
    {
        queue.TryEnqueue("admin alert email", services => SendAsync(services, email, subject, message));
        return Task.CompletedTask;
    }

    internal async Task SendAsync(IServiceProvider services, string email, string subject, string message)
    {
        try
        {
            await services.GetRequiredService<SmtpEmailSender>().SendAdminAlertAsync(email, subject, message);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The address stays out of the log: it's personal data.
            LogEmailFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Emailing an admin alert failed")]
    private static partial void LogEmailFailed(ILogger logger, Exception exception);
}
