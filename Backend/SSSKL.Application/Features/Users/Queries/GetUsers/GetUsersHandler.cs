using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Users.Queries.GetUsers;

internal sealed class GetUsersHandler(
    IApplicationUserRepository applicationUserRepository,
    IRoleRepository roleRepository)
    : IRequestHandler<GetUsersQuery, PaginationObject<ApplicationUserDto>>
{
    public async ValueTask<PaginationObject<ApplicationUserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        if (!request.ForAdmin)
        {
            var users = await applicationUserRepository.GetAllPaged(request.Skip, request.Take);
            return new PaginationObject<ApplicationUserDto>
            {
                Items = users.Select(u => u.ToDto()).ToList(),
                TotalCount = await applicationUserRepository.GetCount()
            };
        }

        var adminUsers = await applicationUserRepository.GetAllForAdminPaged(request.Skip, request.Take);
        // The roles of the whole page in one query: the admin pages filter and group on them (e.g. bulk charge).
        var rolesByUser = await roleRepository.GetRoleNamesByUserIds(adminUsers.Select(u => u.Id));

        return new PaginationObject<ApplicationUserDto>
        {
            Items = adminUsers.Select(u =>
            {
                var roles = rolesByUser.TryGetValue(u.Id, out var names) ? names : [];
                var dto = u.ToDto();
                dto.Roles = roles.ToList();
                dto.MembershipPending = Roles.IsMembershipPending(roles);
                dto.ArchivedOn = u.ArchivedOn;
                return dto;
            }).ToList(),
            TotalCount = await applicationUserRepository.GetCountAll()
        };
    }
}
