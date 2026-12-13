using MediatR;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Users.Queries.GetUsers;

internal sealed class GetUsersHandler(
    IApplicationUserRepository applicationUserRepository,
    IRoleRepository roleRepository)
    : IRequestHandler<GetUsersQuery, PaginationObject<ApplicationUserDto>>
{
    private static readonly string[] ApprovedRoles = [Roles.Admin, Roles.User, Roles.Kiosk, Roles.Reviewer];

    public async Task<PaginationObject<ApplicationUserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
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
        // Pending = Guest without an approved role (Roles.IsMembershipPending), in two queries for the whole page.
        var guests = (await roleRepository.GetUserIdsInRoles([Roles.Guest])).ToHashSet();
        var approved = (await roleRepository.GetUserIdsInRoles(ApprovedRoles)).ToHashSet();

        return new PaginationObject<ApplicationUserDto>
        {
            Items = adminUsers.Select(u =>
            {
                var dto = u.ToDto();
                dto.MembershipPending = guests.Contains(u.Id) && !approved.Contains(u.Id);
                dto.ArchivedOn = u.ArchivedOn;
                return dto;
            }).ToList(),
            TotalCount = await applicationUserRepository.GetCountAll()
        };
    }
}
