using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.RoleManagement.Commands.UpdateRole;

internal sealed class UpdateRoleHandler(RoleManager<IdentityRole> roleManager, IAuditLog auditLog)
    : IRequestHandler<UpdateRoleCommand, RoleResult>
{
    public async ValueTask<RoleResult> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await RoleRules.GetEditable(roleManager, request.Id, "update");

        if (await roleManager.RoleExistsAsync(request.Name) &&
            !string.Equals(role.Name, request.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException($"Role '{request.Name}' already exists.");
        }

        var oldName = role.Name;
        role.Name = request.Name;
        var result = await roleManager.UpdateAsync(role);
        if (result.Succeeded && oldName != role.Name)
            await auditLog.RecordAsync(new AuditRecord(AuditActions.RoleUpdated, "Role", role.Id, role.Name)
            {
                Before = new { name = oldName },
                After = new { name = role.Name }
            }, cancellationToken);

        return result.Succeeded
            ? RoleResult.Success(new RoleDto { Id = role.Id, Name = role.Name })
            : RoleResult.Failed(result);
    }
}
