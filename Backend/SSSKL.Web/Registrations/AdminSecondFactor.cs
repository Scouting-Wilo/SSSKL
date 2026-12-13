using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Hosting;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Admins need two-factor authentication or a passkey before they can use admin endpoints. Until then those answer
/// 403 with <see cref="ProblemCode"/>, and <c>GET v1/applicationuser/me</c> says <c>secondFactorRequired</c> so the
/// SPA shows a banner. Setting it up goes through the identity endpoints, which stay open.
/// <c>Security:RequireAdminSecondFactor</c> turns it off; it is off by default in the test environments.
/// </summary>
public sealed class AdminSecondFactor(UserManager<ApplicationUser> userManager, IConfiguration configuration, IHostEnvironment environment)
{
    public const string ProblemCode = "admin_second_factor_required";

    /// <summary>
    /// Claim <see cref="AdminSecondFactorFilter"/> adds, in place of the Admin role, to an admin without a second
    /// factor on endpoints that check for admins inside (deleting anyone's order, editing anyone's event, ...).
    /// </summary>
    public const string RestrictedClaimType = "ssskl:admin_without_second_factor";

    public bool Enabled => configuration.GetValue("Security:RequireAdminSecondFactor", !environment.IsTestLike());

    /// <summary>True for an admin without 2FA or a passkey, while the rule is on.</summary>
    public async Task<bool> IsMissingAsync(ClaimsPrincipal principal)
    {
        if (principal.HasClaim(RestrictedClaimType, "true"))
            return true;

        if (!Enabled || !principal.IsInRole(Roles.Admin))
            return false;

        if (await userManager.GetUserAsync(principal) is not { } user)
            return false;

        if (await userManager.GetTwoFactorEnabledAsync(user))
            return false;

        return (await userManager.GetPasskeysAsync(user)).Count == 0;
    }
}

/// <summary>
/// Refuses admin endpoints to admins that have no second factor. Member endpoints (their roles include User) and
/// an endpoint that also allows another role the user has (e.g. <c>Admin,Kiosk</c> for a kiosk admin) stay open,
/// but there the admin acts as a member: the Admin role is taken out of the request's principal (and out of
/// <see cref="SSSKL.Application.Shared.IUserRoleProvider"/> for this user), so checks like
/// <c>User.IsInRole("Admin")</c> in a controller don't hand out admin powers without the second factor.
/// </summary>
public sealed class AdminSecondFactorFilter(AdminSecondFactor secondFactor) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || context.Result != null)
            return;

        var roleSets = context.ActionDescriptor.EndpointMetadata
            .OfType<IAuthorizeData>()
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles))
            .Select(a => a.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToList();

        // An admin endpoint lists Admin but not User (member endpoints such as ordering list User, Admin and Kiosk).
        // Every role set must be met, and one that lets the user in through another role doesn't need the rule.
        var needsAdmin = roleSets.Any(roles =>
            roles.Contains(Roles.Admin, StringComparer.OrdinalIgnoreCase) &&
            !roles.Contains(Roles.User, StringComparer.OrdinalIgnoreCase) &&
            !roles.Any(r => !string.Equals(r, Roles.Admin, StringComparison.OrdinalIgnoreCase) && user.IsInRole(r)));
        if (!user.IsInRole(Roles.Admin) || !await secondFactor.IsMissingAsync(user))
            return;

        if (!needsAdmin)
        {
            context.HttpContext.User = WithoutAdminRole(user);
            return;
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Second factor required",
            Detail = "Stel tweestapsverificatie of een passkey in om beheerfuncties te gebruiken.",
            Type = "https://ssskl.scoutingwilo.nl/problems/" + AdminSecondFactor.ProblemCode
        };
        problem.Extensions["code"] = AdminSecondFactor.ProblemCode;
        context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
    }

    private static ClaimsPrincipal WithoutAdminRole(ClaimsPrincipal user)
    {
        var principal = new ClaimsPrincipal();
        foreach (var identity in user.Identities)
        {
            var claims = identity.Claims.Where(c =>
                !(c.Type == identity.RoleClaimType && string.Equals(c.Value, Roles.Admin, StringComparison.OrdinalIgnoreCase)));
            var copy = new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType);
            if (identity.IsAuthenticated && principal.Identities.All(i => !i.IsAuthenticated))
                copy.AddClaim(new Claim(AdminSecondFactor.RestrictedClaimType, "true"));
            principal.AddIdentity(copy);
        }
        return principal;
    }
}
