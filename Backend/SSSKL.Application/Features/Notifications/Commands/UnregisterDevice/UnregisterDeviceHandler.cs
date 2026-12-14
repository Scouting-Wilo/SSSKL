using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.UnregisterDevice;

internal sealed class UnregisterDeviceHandler(IDevicePushTokenRepository tokenRepository) : IRequestHandler<UnregisterDeviceCommand>
{
    public async ValueTask<Unit> Handle(UnregisterDeviceCommand request, CancellationToken cancellationToken)
    {
        await tokenRepository.Delete(request.UserId, request.Token.Trim());
        return Unit.Value;
    }
}
