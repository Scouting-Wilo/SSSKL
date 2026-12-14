using Mediator;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Notifications.Commands.RegisterDevice;

internal sealed class RegisterDeviceHandler(IDevicePushTokenRepository tokenRepository) : IRequestHandler<RegisterDeviceCommand>
{
    public async ValueTask<Unit> Handle(RegisterDeviceCommand request, CancellationToken cancellationToken)
    {
        var token = request.Device.Token.Trim();
        if (string.IsNullOrEmpty(token))
            throw new ArgumentException("Token is required.");

        if (!Enum.TryParse<DevicePlatform>(request.Device.Platform, ignoreCase: true, out var platform) ||
            !Enum.IsDefined(platform))
            throw new ArgumentException("Platform must be Android or Ios.");

        await tokenRepository.Upsert(request.UserId, token, platform);
        return Unit.Value;
    }
}
