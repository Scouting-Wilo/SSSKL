using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Marks a controller or action that accounts waiting for approval (Guest only) may use, e.g. their own account,
/// notifications and settings. Review accounts (Reviewer only) may also write to these endpoints.
/// See <see cref="MembershipFilter"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class GuestAccessAttribute : Attribute;

/// <summary>Reads the current roles of a signed-in user from the database.</summary>
public interface IMembershipRoles
{
    /// <summary>The user's roles, or null when the user no longer exists.</summary>
    Task<IList<string>?> GetRolesAsync(ClaimsPrincipal principal);
}

public sealed class IdentityMembershipRoles(UserManager<ApplicationUser> userManager) : IMembershipRoles
{
    public async Task<IList<string>?> GetRolesAsync(ClaimsPrincipal principal) =>
        await userManager.GetUserAsync(principal) is { } user ? await userManager.GetRolesAsync(user) : null;
}

/// <summary>
/// Keeps self-registered accounts out of member data until an admin approves them, and keeps review accounts
/// read-only:
/// <list type="bullet">
/// <item>A pending account (<see cref="Roles.IsMembershipPending"/>) gets 403 <c>membership_pending</c> on every
/// endpoint except <see cref="GuestAccessAttribute"/> and <see cref="AllowAnonymousAttribute"/> ones.</item>
/// <item>A review account (<see cref="Roles.IsReadOnly"/>) gets 403 <c>reviewer_read_only</c> for anything but
/// GET/HEAD/OPTIONS, except on <see cref="GuestAccessAttribute"/> endpoints (its own account).</item>
/// </list>
/// The claims decide cheaply who can't be restricted (any Admin, User or Kiosk role); the others are checked
/// against the database, so an account an admin just approved isn't held back by an older token.
/// Identity minimal APIs and the SignalR hub don't run MVC filters and are unaffected.
/// </summary>
public sealed class MembershipFilter(IMembershipRoles membershipRoles) : IAsyncAuthorizationFilter
{
    public const string PendingCode = "membership_pending";
    public const string ReadOnlyCode = "reviewer_read_only";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || context.Result != null)
            return;

        // Accounts with a role that can write are never restricted; no database call for them.
        if (user.IsInRole(Roles.Admin) || user.IsInRole(Roles.User) || user.IsInRole(Roles.Kiosk))
            return;

        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
            return;
        var guestAccess = metadata.OfType<GuestAccessAttribute>().Any();
        if (guestAccess)
            return;

        var roles = await membershipRoles.GetRolesAsync(user);
        if (roles == null)
            return;

        var code = Evaluate(roles, context.HttpContext.Request.Method, guestAccess);
        if (code != null)
            context.Result = Problem(code);
    }

    /// <summary>The problem code that refuses this request, or null when it may go through.</summary>
    public static string? Evaluate(IList<string> roles, string method, bool guestAccess)
    {
        if (guestAccess)
            return null;
        if (Roles.IsMembershipPending(roles))
            return PendingCode;
        if (Roles.IsReadOnly(roles) && !IsSafe(method))
            return ReadOnlyCode;
        return null;
    }

    private static bool IsSafe(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

    private static ObjectResult Problem(string code)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = code == PendingCode ? "Membership pending" : "Read-only account",
            Detail = code == PendingCode
                ? "Je account wacht op goedkeuring door een beheerder."
                : "Dit account kan alleen kijken, niet wijzigen of bestellen.",
            Type = "https://ssskl.scoutingwilo.nl/problems/" + code
        };
        problem.Extensions["code"] = code;
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
