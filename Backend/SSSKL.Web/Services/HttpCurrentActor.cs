using System.Security.Claims;
using SSSKL.Contracts.Services;

namespace SSSKL.Web.Services;

/// <summary>The signed-in user of the current HTTP request, for the audit log.</summary>
public sealed class HttpCurrentActor(IHttpContextAccessor httpContextAccessor) : ICurrentActor
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? UserName => User?.Identity?.Name;
}
