using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Shared;

internal sealed class UserRoleProvider(
    IRoleRepository roleRepository,
    IApplicationUserRepository applicationUserRepository,
    ICurrentActor? currentActor = null) : IUserRoleProvider
{
    public async Task<IList<string>> GetRoles(string userId)
    {
        // Most requests ask for this, so it is one query for the role names. Only a user without roles (archived,
        // or unknown) costs a second one, to tell the two apart.
        var byUser = await roleRepository.GetRoleNamesByUserIds([userId]);
        IList<string> roles;
        if (byUser.TryGetValue(userId, out var names))
        {
            roles = names.ToList();
        }
        else
        {
            _ = await applicationUserRepository.FindById(userId)
                ?? throw new NotFoundException("ApplicationUser not found");
            roles = [];
        }

        // An admin without the required second factor acts as a member in this request (AdminSecondFactor)
        if (currentActor is { AdminRestricted: true } && string.Equals(currentActor.UserId, userId, StringComparison.Ordinal))
            return roles.Where(r => !string.Equals(r, Roles.Admin, StringComparison.OrdinalIgnoreCase)).ToList();

        return roles;
    }
}
