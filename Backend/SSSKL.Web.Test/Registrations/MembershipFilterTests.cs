using System.Security.Claims;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using NSubstitute;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;

namespace SSSKL.Web.Test.Registrations;

[TestClass]
public class MembershipFilterTests
{
    private readonly IMembershipRoles _roles = Substitute.For<IMembershipRoles>();

    private static AuthorizationFilterContext Context(string method, string[] claimRoles, params object[] metadata)
    {
        var identity = new ClaimsIdentity(
            claimRoles.Select(r => new Claim(ClaimTypes.Role, r)).Append(new Claim(ClaimTypes.NameIdentifier, "u1")),
            authenticationType: "Test");
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        http.Request.Method = method;
        var action = new ActionDescriptor { EndpointMetadata = metadata.ToList() };
        return new AuthorizationFilterContext(new ActionContext(http, new RouteData(), action), []);
    }

    private async Task<string?> Run(string method, string[] dbRoles, string[]? claimRoles = null, params object[] metadata)
    {
        _roles.GetRolesAsync(Arg.Any<ClaimsPrincipal>()).Returns(dbRoles.ToList());
        var context = Context(method, claimRoles ?? dbRoles, metadata);
        await new MembershipFilter(_roles).OnAuthorizationAsync(context);
        return context.Result is ObjectResult { Value: ProblemDetails problem } ? (string?)problem.Extensions["code"] : null;
    }

    [TestMethod]
    public async Task PendingGuest_IsRefused() =>
        (await Run("GET", [Roles.Guest])).Should().Be(MembershipFilter.PendingCode);

    [TestMethod]
    public async Task PendingGuest_OnGuestAccessEndpoint_IsLetThrough() =>
        (await Run("POST", [Roles.Guest], null, new GuestAccessAttribute())).Should().BeNull();

    [TestMethod]
    public async Task PendingGuest_OnAnonymousEndpoint_IsLetThrough() =>
        (await Run("GET", [Roles.Guest], null, new AllowAnonymousAttribute())).Should().BeNull();

    [TestMethod]
    public async Task Member_IsNeverCheckedAgainstTheDatabase()
    {
        (await Run("POST", [Roles.User])).Should().BeNull();
        await _roles.DidNotReceive().GetRolesAsync(Arg.Any<ClaimsPrincipal>());
    }

    [TestMethod]
    public async Task GuestApprovedSinceTheTokenWasIssued_IsLetThrough() =>
        (await Run("GET", [Roles.Guest, Roles.User], claimRoles: [Roles.Guest])).Should().BeNull();

    [TestMethod]
    [DataRow("GET")]
    [DataRow("HEAD")]
    [DataRow("OPTIONS")]
    public async Task Reviewer_MayRead(string method) =>
        (await Run(method, [Roles.Reviewer])).Should().BeNull();

    [TestMethod]
    [DataRow("POST")]
    [DataRow("PUT")]
    [DataRow("PATCH")]
    [DataRow("DELETE")]
    public async Task Reviewer_MayNotWrite(string method) =>
        (await Run(method, [Roles.Reviewer])).Should().Be(MembershipFilter.ReadOnlyCode);

    [TestMethod]
    public async Task Reviewer_MayChangeTheirOwnAccount() =>
        (await Run("DELETE", [Roles.Reviewer], null, new GuestAccessAttribute())).Should().BeNull();

    [TestMethod]
    public async Task ReviewerWithGuestRole_IsNotPending() =>
        (await Run("GET", [Roles.Reviewer, Roles.Guest])).Should().BeNull();

    [TestMethod]
    public async Task UnauthenticatedRequests_AreLeftToAuthorization()
    {
        var http = new DefaultHttpContext();
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), []);

        await new MembershipFilter(_roles).OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
    }

    [TestMethod]
    public void Evaluate_IsPure()
    {
        MembershipFilter.Evaluate([Roles.Guest], "GET", guestAccess: false).Should().Be(MembershipFilter.PendingCode);
        MembershipFilter.Evaluate([Roles.Guest], "GET", guestAccess: true).Should().BeNull();
        MembershipFilter.Evaluate([Roles.Reviewer], "POST", guestAccess: false).Should().Be(MembershipFilter.ReadOnlyCode);
        MembershipFilter.Evaluate([Roles.User], "POST", guestAccess: false).Should().BeNull();
    }
}
