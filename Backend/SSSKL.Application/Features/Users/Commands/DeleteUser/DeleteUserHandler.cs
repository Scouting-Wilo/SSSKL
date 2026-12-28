using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.DeleteUser;

internal sealed class DeleteUserHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IUserImageRepository userImageRepository,
    IBlobStorageAgent blobAgent,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts) : IRequestHandler<DeleteUserCommand>
{
    internal const string SaldoNotZeroMessage = "Je saldo moet op € 0,00 staan voordat je je account kunt verwijderen.";
    internal const string AlreadyArchivedMessage = "Dit account is al gearchiveerd.";

    public async ValueTask<Unit> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var existing = await request.User.Resolve(applicationUserRepository);
        var user = await userManager.FindByIdAsync(existing.Id)
                   ?? throw new NotFoundException("ApplicationUser not found");

        if (user.ArchivedOn != null)
            throw new ConflictException(AlreadyArchivedMessage);
        // Members settle their saldo first, so no debt (or credit) disappears with the account.
        if (request.SelfService && user.Saldo != 0)
            throw new ConflictException(SaldoNotZeroMessage);

        var roles = await userManager.GetRolesAsync(user);
        var before = new
        {
            userName = user.UserName,
            email = user.Email,
            name = user.FullName,
            saldo = user.Saldo,
            roles = string.Join(", ", roles)
        };

        // The picture is personal data too; the blob goes before the account is anonymised or deleted.
        await ProfilePictures.Remove(user, userImageRepository, blobAgent, userManager);

        // A registration nobody approved yet, with nothing to keep for the bookkeeping, goes for good.
        if (Roles.IsMembershipPending(roles) && !await applicationUserRepository.HasHistory(user.Id))
        {
            (await userManager.DeleteAsync(user)).ThrowIfFailed();
            await auditLog.RecordAsync(new AuditRecord(AuditActions.UserDeleted, "User", user.Id, before.userName)
            {
                TargetUserId = user.Id,
                TargetUserName = before.userName,
                Before = before,
                After = new { removed = true }
            }, cancellationToken);
            return Unit.Value;
        }

        await applicationUserRepository.Archive(user.Id, $"archived-{Guid.NewGuid():N}", DateTime.UtcNow);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.UserDeleted, "User", user.Id, before.userName)
        {
            TargetUserId = user.Id,
            TargetUserName = before.userName,
            Before = before,
            After = new { archived = true, saldo = user.Saldo }
        }, cancellationToken);
        await adminAlerts.MemberDeletedAsync(user.Id, before.userName, cancellationToken);

        return Unit.Value;
    }
}
