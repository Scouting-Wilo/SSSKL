using MediatR;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.DeleteUser;

internal sealed class DeleteUserHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts) : IRequestHandler<DeleteUserCommand>
{
    public async Task Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var existing = await request.User.Resolve(applicationUserRepository);
        var user = await userManager.FindByIdAsync(existing.Id)
                   ?? throw new NotFoundException("ApplicationUser not found");

        var roles = await userManager.GetRolesAsync(user);
        (await userManager.DeleteAsync(user)).ThrowIfFailed();

        await auditLog.RecordAsync(new AuditRecord(AuditActions.UserDeleted, "User", user.Id, user.UserName)
        {
            TargetUserId = user.Id,
            TargetUserName = user.UserName,
            Before = new
            {
                userName = user.UserName,
                email = user.Email,
                name = user.FullName,
                saldo = user.Saldo,
                roles = string.Join(", ", roles)
            }
        }, cancellationToken);
        await adminAlerts.MemberDeletedAsync(user.Id, user.UserName, cancellationToken);
    }
}
