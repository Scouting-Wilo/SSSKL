using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Notifications.Queries.GetDevices;

/// <summary>The user's devices that get push notifications (app installs and browsers), most recently seen first.</summary>
public sealed record GetDevicesQuery(string UserId) : IRequest<IReadOnlyList<UserDeviceDto>>;
