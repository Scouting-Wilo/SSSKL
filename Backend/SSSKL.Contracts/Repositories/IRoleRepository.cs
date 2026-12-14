using Microsoft.AspNetCore.Identity;

namespace SSSKL.Contracts.Repositories;

public interface IRoleRepository
{
    Task<IList<IdentityRole>> GetAll();
    Task<IList<IdentityRole>> GetByNames(IEnumerable<string> names);
    Task<IList<string>> GetUserIdsInRoles(IEnumerable<string> roleNames);

    /// <summary>The role names of each of these users, in one query; users without roles are left out.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetRoleNamesByUserIds(IEnumerable<string> userIds);
}
