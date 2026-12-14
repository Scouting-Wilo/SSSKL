using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Users.Commands.NotifyPendingRegistration;

internal sealed class NotifyPendingRegistrationHandler(
    IApplicationUserRepository userRepository,
    IUserRoleProvider roleProvider,
    IRoleRepository roleRepository,
    IUserNotifier userNotifier) : IRequestHandler<NotifyPendingRegistrationCommand>
{
    internal const string AdminUsersLink = "/admin/users";

    public async ValueTask<Unit> Handle(NotifyPendingRegistrationCommand request, CancellationToken cancellationToken)
    {
        var roles = await roleProvider.GetRoles(request.UserId);
        if (!Roles.IsMembershipPending(roles)) return Unit.Value;

        var user = await userRepository.GetById(request.UserId);
        var adminIds = await roleRepository.GetUserIdsInRoles([Roles.Admin]);
        if (adminIds.Count == 0) return Unit.Value;

        var name = string.Join(' ', new[] { user.Name, user.Surname }.Where(n => !string.IsNullOrWhiteSpace(n)));
        if (string.IsNullOrWhiteSpace(name)) name = user.UserName ?? "Iemand";

        await userNotifier.NotifyManyAsync(
            adminIds,
            "Nieuwe registratie",
            $"Nieuwe registratie: {name} wacht op goedkeuring.",
            AdminUsersLink,
            sendPush: true,
            NotificationType.AdminAlerts);

        return Unit.Value;
    }
}
