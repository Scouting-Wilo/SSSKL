using Mediator;

namespace SSSKL.Application.Features.Notifications.Commands.RemoveDevice;

/// <summary>Stops push notifications to one of the user's devices (app or browser), by the id from the device list.</summary>
public sealed record RemoveDeviceCommand(string UserId, Guid DeviceId) : IRequest;
