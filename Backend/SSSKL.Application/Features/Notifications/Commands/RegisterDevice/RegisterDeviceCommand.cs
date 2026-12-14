using Mediator;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Notifications.Commands.RegisterDevice;

/// <summary>Stores the mobile app's push token for the signed-in user.</summary>
public sealed record RegisterDeviceCommand(string UserId, DevicePushTokenDto Device) : IRequest;
