using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.UpdateUser;

internal sealed class UpdateUserHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts,
    IUserNotifier userNotifier,
    IMemberEmailSender memberEmail,
    ILogger<UpdateUserHandler> logger) : IRequestHandler<UpdateUserCommand, ApplicationUserDetailedDto>
{
    internal const string ApprovedTitle = "Je account is goedgekeurd";
    internal const string ApprovedMessage = "Welkom bij SSSKL! Je kunt nu bestellen, je saldo bekijken en meedoen met evenementen.";

    public async ValueTask<ApplicationUserDetailedDto> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var existing = await request.User.Resolve(applicationUserRepository);

        var isOwner = !string.IsNullOrWhiteSpace(request.RequesterUsername) &&
                      string.Equals(request.RequesterUsername, existing.UserName, StringComparison.OrdinalIgnoreCase);
        if (!request.IsAdmin && !isOwner)
            throw new UnauthorizedAccessException("Only admins can update other users.");

        var user = await userManager.FindByIdAsync(existing.Id)
                   ?? throw new NotFoundException("ApplicationUser not found");
        var dto = request.Changes;
        var rolesBefore = await userManager.GetRolesAsync(user);
        var wasAdmin = IsAdmin(rolesBefore);
        var before = request.IsAdmin ? Snapshot(user, rolesBefore) : null;

        await UpdateIdentityFields(user, dto);
        await UpdateProfileFields(user, dto);
        await ResetPassword(user, dto.Password);
        await ReplaceRoles(user, dto.Roles);

        var updated = await userManager.FindByIdAsync(user.Id) ?? user;
        var roles = await userManager.GetRolesAsync(updated);

        if (before != null)
        {
            var after = Snapshot(updated, roles);
            after["passwordReset"] = !string.IsNullOrEmpty(dto.Password);
            before["passwordReset"] = false;
            if (AuditDiff.Changes(before, after) is (var changedBefore, var changedAfter))
            {
                await auditLog.RecordAsync(new AuditRecord(AuditActions.UserUpdated, "User", updated.Id, updated.UserName)
                {
                    TargetUserId = updated.Id,
                    TargetUserName = updated.UserName,
                    Before = changedBefore,
                    After = changedAfter
                }, cancellationToken);
            }
        }

        if (!wasAdmin && IsAdmin(roles))
            await adminAlerts.AdminRoleGrantedAsync(updated.Id, updated.UserName, cancellationToken);

        if (Roles.IsMembershipPending(rolesBefore) && !Roles.IsMembershipPending(roles) && updated.ArchivedOn is null)
            await NotifyApprovedAsync(updated);

        return updated.ToDetailedDto(roles);
    }

    /// <summary>
    /// An admin approved a pending account: tell the member in the app (push) and by email, so they don't have to
    /// keep checking. Best effort: the approval itself is saved.
    /// </summary>
    private async Task NotifyApprovedAsync(ApplicationUser user)
    {
        try
        {
            await userNotifier.NotifyAsync(user.Id, ApprovedTitle, ApprovedMessage, "/pos", sendPush: true);
            if (!string.IsNullOrWhiteSpace(user.Email) && user.EmailConfirmed)
                await memberEmail.SendMemberEmailAsync(user.Email, ApprovedTitle, ApprovedMessage, "/pos", "Naar SSSKL");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Telling user {UserId} about their approval failed", user.Id);
        }
    }

    private static bool IsAdmin(IEnumerable<string> roles) => roles.Contains(Roles.Admin, StringComparer.OrdinalIgnoreCase);

    // The password itself is never recorded, only that an admin set a new one.
    private static Dictionary<string, object?> Snapshot(ApplicationUser user, IEnumerable<string> roles) => new()
    {
        ["userName"] = user.UserName,
        ["email"] = user.Email,
        ["phoneNumber"] = user.PhoneNumber,
        ["name"] = user.Name,
        ["surname"] = user.Surname,
        ["description"] = user.Description,
        ["roles"] = string.Join(", ", roles.Order(StringComparer.OrdinalIgnoreCase))
    };

    private async Task UpdateIdentityFields(ApplicationUser user, ApplicationUserUpdateDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.UserName) && dto.UserName != user.UserName)
        {
            (await userManager.SetUserNameAsync(user, dto.UserName)).ThrowIfFailed();
            user.UserName = dto.UserName;
        }

        if (!string.IsNullOrWhiteSpace(dto.Email) && dto.Email != user.Email)
        {
            (await userManager.SetEmailAsync(user, dto.Email)).ThrowIfFailed();
            user.Email = dto.Email;
        }

        if (dto.PhoneNumber != null && dto.PhoneNumber != user.PhoneNumber)
        {
            (await userManager.SetPhoneNumberAsync(user, dto.PhoneNumber)).ThrowIfFailed();
            user.PhoneNumber = dto.PhoneNumber;
        }
    }

    private async Task UpdateProfileFields(ApplicationUser user, ApplicationUserUpdateDto dto)
    {
        var needsUpdate = false;
        if (dto.Name != null && dto.Name != user.Name)
        {
            user.Name = dto.Name;
            needsUpdate = true;
        }
        if (dto.Surname != null && dto.Surname != user.Surname)
        {
            user.Surname = dto.Surname;
            needsUpdate = true;
        }
        if (dto.Description != null && dto.Description != user.Description)
        {
            user.Description = dto.Description;
            needsUpdate = true;
        }
        if (needsUpdate)
        {
            (await userManager.UpdateAsync(user)).ThrowIfFailed();
        }
    }

    // A reset token lets an admin set a password without knowing the current one
    private async Task ResetPassword(ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
            return;

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        (await userManager.ResetPasswordAsync(user, token, password)).ThrowIfFailed();
    }

    // Replace all roles with the requested set
    private async Task ReplaceRoles(ApplicationUser user, IList<string>? roles)
    {
        if (roles == null || roles.Count == 0)
            return;

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
        {
            (await userManager.RemoveFromRolesAsync(user, currentRoles)).ThrowIfFailed();
        }
        (await userManager.AddToRolesAsync(user, roles)).ThrowIfFailed();
    }
}
