using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.RoleManagement.Commands.DeleteRole;

internal sealed class DeleteRoleHandler(RoleManager<IdentityRole> roleManager, IAuditLog auditLog)
    : IRequestHandler<DeleteRoleCommand, RoleResult>
{
    public async ValueTask<RoleResult> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await RoleRules.GetEditable(roleManager, request.Id, "delete");
        var result = await roleManager.DeleteAsync(role);
        if (result.Succeeded)
            await auditLog.RecordAsync(new AuditRecord(AuditActions.RoleDeleted, "Role", role.Id, role.Name)
            {
                Before = new { name = role.Name }
            }, cancellationToken);

        return result.Succeeded ? RoleResult.Success(null) : RoleResult.Failed(result);
    }
}
