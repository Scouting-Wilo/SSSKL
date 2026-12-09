using MediatR;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Notifications.Commands.RemoveDevice;

internal sealed class RemoveDeviceHandler(
    IDevicePushTokenRepository tokenRepository,
    IPushSubscriptionRepository subscriptionRepository) : IRequestHandler<RemoveDeviceCommand>
{
    public async Task Handle(RemoveDeviceCommand request, CancellationToken cancellationToken)
    {
        if (await tokenRepository.DeleteById(request.UserId, request.DeviceId)) return;
        if (await subscriptionRepository.DeleteById(request.UserId, request.DeviceId)) return;
        throw new NotFoundException("Device not found");
    }
}
