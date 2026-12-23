using Microsoft.AspNetCore.Identity;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Services;

public class NoOpEmailSender : IEmailSender<ApplicationUser>, ISecurityAlertSender, IAdminAlertSender, IMemberEmailSender
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) => Task.CompletedTask;
    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) => Task.CompletedTask;
    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) => Task.CompletedTask;
    public Task SendSecurityAlertAsync(ApplicationUser user, string email, SecurityAlert alert) => Task.CompletedTask;
    public Task SendAdminAlertAsync(string email, string subject, string message) => Task.CompletedTask;
    public Task SendMemberEmailAsync(string email, string subject, string message, string? path = null, string? buttonText = null) => Task.CompletedTask;
}
