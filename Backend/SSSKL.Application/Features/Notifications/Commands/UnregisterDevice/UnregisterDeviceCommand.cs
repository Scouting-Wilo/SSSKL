using Mediator;

namespace SSSKL.Application.Features.Notifications.Commands.UnregisterDevice;

/// <summary>Stops pushes to the device (the app signs out).</summary>
public sealed record UnregisterDeviceCommand(string UserId, string Token) : IRequest;
