using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Queries.GetNotificationPreferences;

internal sealed class GetNotificationPreferencesHandler(
    INotificationPreferenceRepository preferenceRepository,
    IUserRoleProvider roleProvider) : IRequestHandler<GetNotificationPreferencesQuery, IList<NotificationPreferenceDto>>
{
    public async ValueTask<IList<NotificationPreferenceDto>> Handle(GetNotificationPreferencesQuery request, CancellationToken cancellationToken)
    {
        var roles = await roleProvider.GetRoles(request.UserId);
        var stored = (await preferenceRepository.GetForUser(request.UserId)).ToDictionary(p => p.Type, p => p.PushEnabled);

        return NotificationTypes.ConfigurableFor(roles)
            .Select(type => new NotificationPreferenceDto
            {
                Type = type,
                PushEnabled = stored.GetValueOrDefault(type, true)
            })
            .ToList();
    }
}
