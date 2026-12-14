using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SSSKL.Web.Registrations;

namespace SSSKL.Web.Test.Registrations;

[TestClass]
public class FrontDoorAndCorsTests
{
    private const string FrontDoorId = "4b6e2f0a-1c2d-4e5f-8a9b-0c1d2e3f4a5b";

    private static DefaultHttpContext Request(string? fdid, string? clientIp)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("147.243.1.1"); // a Front Door edge
        if (fdid != null) context.Request.Headers[FrontDoorClientIp.FrontDoorIdHeader] = fdid;
        if (clientIp != null) context.Request.Headers[FrontDoorClientIp.ClientIpHeader] = clientIp;
        return context;
    }

    [TestMethod]
    public void FrontDoorRequest_UsesTheClientAddress()
    {
        var context = Request(FrontDoorId, "203.0.113.7");
        FrontDoorClientIp.Apply(context, FrontDoorId);
        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse("203.0.113.7"));
    }

    [TestMethod]
    [DataRow(null, "203.0.113.7")]
    [DataRow("another-front-door", "203.0.113.7")]
    [DataRow(FrontDoorId, null)]
    [DataRow(FrontDoorId, "not-an-ip")]
    public void OtherRequests_KeepTheirAddress(string? fdid, string? clientIp)
    {
        var context = Request(fdid, clientIp);
        FrontDoorClientIp.Apply(context, FrontDoorId);
        context.Connection.RemoteIpAddress.Should().Be(IPAddress.Parse("147.243.1.1"));
    }

    private static CorsPolicy Policy(bool allowLocalhost)
    {
        var services = new ServiceCollection().AddCorsRegistrations("ssskl.scoutingwilo.nl", allowLocalhost).BuildServiceProvider();
        return services.GetRequiredService<IOptions<CorsOptions>>().Value.GetPolicy(CorsRegistrations.FrontendPolicy)!;
    }

    [TestMethod]
    public void Production_AllowsTheSiteButNotLocalhost()
    {
        var policy = Policy(allowLocalhost: false);
        policy.Origins.Should().Contain("https://ssskl.scoutingwilo.nl");
        policy.Origins.Should().NotContain(o => o.Contains("localhost"));
        policy.SupportsCredentials.Should().BeTrue();
    }

    [TestMethod]
    public void Development_AlsoAllowsTheDevServers()
    {
        Policy(allowLocalhost: true).Origins.Should().Contain("http://localhost:4200");
    }
}
