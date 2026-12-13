using Microsoft.AspNetCore.Identity;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Shared;

internal sealed class UserRoleProvider(UserManager<ApplicationUser> userManager, ICurrentActor? currentActor = null) : IUserRoleProvider
{
    public async Task<IList<string>> GetRoles(string userId)
    {
        var user = await userManager.FindByIdAsync(userId)
                   ?? throw new NotFoundException("ApplicationUser not found");
        var roles = await userManager.GetRolesAsync(user);

        // An admin without the required second factor acts as a member in this request (AdminSecondFactor)
        if (currentActor is { AdminRestricted: true } && string.Equals(currentActor.UserId, userId, StringComparison.Ordinal))
            return roles.Where(r => !string.Equals(r, Roles.Admin, StringComparison.OrdinalIgnoreCase)).ToList();

        return roles;
    }
}
