using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Notifications.Queries.GetDevices;

internal sealed class GetDevicesHandler(
    IDevicePushTokenRepository tokenRepository,
    IPushSubscriptionRepository subscriptionRepository) : IRequestHandler<GetDevicesQuery, IReadOnlyList<UserDeviceDto>>
{
    public async ValueTask<IReadOnlyList<UserDeviceDto>> Handle(GetDevicesQuery request, CancellationToken cancellationToken)
    {
        var apps = (await tokenRepository.GetForUser(request.UserId)).Select(t => new UserDeviceDto
        {
            Id = t.Id,
            Kind = "App",
            Platform = t.Platform == DevicePlatform.Ios ? "iOS" : "Android",
            CreatedOn = t.CreatedOn,
            LastSeenOn = t.UpdatedOn
        });
        var browsers = (await subscriptionRepository.GetForUser(request.UserId)).Select(s => new UserDeviceDto
        {
            Id = s.Id,
            Kind = "Browser",
            Platform = BrowserOf(s.Endpoint),
            CreatedOn = s.CreatedOn,
            LastSeenOn = s.CreatedOn
        });

        return apps.Concat(browsers).OrderByDescending(d => d.LastSeenOn).ToList();
    }

    /// <summary>The push service in the endpoint tells the browser family; the endpoint itself is never returned.</summary>
    internal static string BrowserOf(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return "Browser";
        var host = uri.Host;
        if (host.EndsWith("push.apple.com", StringComparison.OrdinalIgnoreCase)) return "Safari";
        if (host.EndsWith("mozilla.com", StringComparison.OrdinalIgnoreCase)) return "Firefox";
        if (host.EndsWith("notify.windows.com", StringComparison.OrdinalIgnoreCase)) return "Edge";
        if (host.EndsWith("googleapis.com", StringComparison.OrdinalIgnoreCase)) return "Chrome";
        return "Browser";
    }
}
