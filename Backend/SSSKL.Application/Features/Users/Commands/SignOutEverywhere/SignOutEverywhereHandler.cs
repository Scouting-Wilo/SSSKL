using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.SignOutEverywhere;

internal sealed class SignOutEverywhereHandler(
    UserManager<ApplicationUser> userManager,
    IDevicePushTokenRepository tokenRepository,
    IPushSubscriptionRepository subscriptionRepository,
    ISecurityAlertSender securityAlertSender,
    ILogger<SignOutEverywhereHandler> logger) : IRequestHandler<SignOutEverywhereCommand>
{
    public async ValueTask<Unit> Handle(SignOutEverywhereCommand request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(request.UserId)
                   ?? throw new NotFoundException("ApplicationUser not found");

        (await userManager.UpdateSecurityStampAsync(user)).ThrowIfFailed();

        // Signed-out devices must not keep showing the user's notifications.
        await tokenRepository.DeleteAllForUser(user.Id);
        await subscriptionRepository.DeleteAllForUser(user.Id);

        if (string.IsNullOrWhiteSpace(user.Email)) return Unit.Value;
        try
        {
            await securityAlertSender.SendSecurityAlertAsync(user, user.Email, SecurityAlert.SignedOutEverywhere);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending a security alert email failed");
        }

        return Unit.Value;
    }
}
