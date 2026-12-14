using Mediator;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Notifications.Commands.RemoveDevice;

internal sealed class RemoveDeviceHandler(
    IDevicePushTokenRepository tokenRepository,
    IPushSubscriptionRepository subscriptionRepository) : IRequestHandler<RemoveDeviceCommand>
{
    public async ValueTask<Unit> Handle(RemoveDeviceCommand request, CancellationToken cancellationToken)
    {
        if (await tokenRepository.DeleteById(request.UserId, request.DeviceId)) return Unit.Value;
        if (await subscriptionRepository.DeleteById(request.UserId, request.DeviceId)) return Unit.Value;
        throw new NotFoundException("Device not found");
    }
}
