using MediatR;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.UnregisterDevice;

internal sealed class UnregisterDeviceHandler(IDevicePushTokenRepository tokenRepository) : IRequestHandler<UnregisterDeviceCommand>
{
    public Task Handle(UnregisterDeviceCommand request, CancellationToken cancellationToken) =>
        tokenRepository.Delete(request.UserId, request.Token.Trim());
}
