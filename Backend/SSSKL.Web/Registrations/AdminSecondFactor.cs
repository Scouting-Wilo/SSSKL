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

    public bool Enabled => configuration.GetValue("Security:RequireAdminSecondFactor", !environment.IsTestLike());

    /// <summary>True for an admin without 2FA or a passkey, while the rule is on.</summary>
    public async Task<bool> IsMissingAsync(ClaimsPrincipal principal)
    {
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
/// an endpoint that also allows another role the user has (e.g. <c>Admin,Kiosk</c> for a kiosk admin) stay open.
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
        if (!needsAdmin || !await secondFactor.IsMissingAsync(user))
            return;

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
}
