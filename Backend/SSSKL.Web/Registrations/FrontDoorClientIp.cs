using System.Net;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Behind Azure Front Door the last X-Forwarded-For hop is a Front Door address, so per-IP limits would count all
/// visitors together. With <c>FrontDoor:Id</c> set (the profile's ID, Front Door's "Overview" page), a request whose
/// <c>X-Azure-FDID</c> header carries that ID gets its client address from <c>X-Azure-ClientIP</c>, which Front Door
/// sets itself. Other requests keep the address UseForwardedHeaders found. Without the setting nothing changes
/// (Docker, development).
/// </summary>
public static class FrontDoorClientIp
{
    public const string FrontDoorIdHeader = "X-Azure-FDID";
    public const string ClientIpHeader = "X-Azure-ClientIP";

    public static IApplicationBuilder UseFrontDoorClientIp(this IApplicationBuilder app, IConfiguration configuration)
    {
        var frontDoorId = configuration["FrontDoor:Id"];
        if (string.IsNullOrWhiteSpace(frontDoorId))
            return app;

        return app.Use((context, next) =>
        {
            Apply(context, frontDoorId);
            return next(context);
        });
    }

    internal static void Apply(HttpContext context, string frontDoorId)
    {
        var headers = context.Request.Headers;
        if (!string.Equals(headers[FrontDoorIdHeader].ToString().Trim(), frontDoorId.Trim(), StringComparison.OrdinalIgnoreCase))
            return;

        if (IPAddress.TryParse(headers[ClientIpHeader].ToString().Trim(), out var clientIp))
            context.Connection.RemoteIpAddress = clientIp;
    }
}
