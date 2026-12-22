using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.UpdateUser;

internal sealed class UpdateUserHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts) : IRequestHandler<UpdateUserCommand, ApplicationUserDetailedDto>
{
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

        return updated.ToDetailedDto(roles);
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

        await UpdatePhoneNumber(user, dto.PhoneNumber);
    }

    /// <summary>
    /// Null leaves the number alone (older clients send null for an empty field), an empty string clears it. A number
    /// sent back unchanged isn't checked again, so a number stored before the check doesn't block other changes.
    /// </summary>
    private async Task UpdatePhoneNumber(ApplicationUser user, string? phoneNumber)
    {
        if (phoneNumber == null || phoneNumber == user.PhoneNumber)
            return;

        var normalized = PhoneNumbers.Normalize(phoneNumber);
        if (normalized == user.PhoneNumber)
            return;

        (await userManager.SetPhoneNumberAsync(user, normalized)).ThrowIfFailed();
        user.PhoneNumber = normalized;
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
