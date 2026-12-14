using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.RoleManagement.Commands.CreateRole;

internal sealed class CreateRoleHandler(RoleManager<IdentityRole> roleManager, IAuditLog auditLog)
    : IRequestHandler<CreateRoleCommand, RoleResult>
{
    public async ValueTask<RoleResult> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        if (await roleManager.RoleExistsAsync(request.Name))
            throw new ConflictException($"Role '{request.Name}' already exists.");

        var newRole = new IdentityRole(request.Name);
        var result = await roleManager.CreateAsync(newRole);
        if (result.Succeeded)
            await auditLog.RecordAsync(new AuditRecord(AuditActions.RoleCreated, "Role", newRole.Id, request.Name)
            {
                After = new { name = request.Name }
            }, cancellationToken);

        return result.Succeeded
            ? RoleResult.Success(new RoleDto { Id = newRole.Id, Name = request.Name })
            : RoleResult.Failed(result);
    }
}
