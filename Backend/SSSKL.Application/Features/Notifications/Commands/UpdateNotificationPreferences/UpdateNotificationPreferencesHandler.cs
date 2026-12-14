using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.UpdateNotificationPreferences;

internal sealed class UpdateNotificationPreferencesHandler(
    INotificationPreferenceRepository preferenceRepository,
    IUserRoleProvider roleProvider) : IRequestHandler<UpdateNotificationPreferencesCommand, IList<NotificationPreferenceDto>>
{
    public async ValueTask<IList<NotificationPreferenceDto>> Handle(UpdateNotificationPreferencesCommand request, CancellationToken cancellationToken)
    {
        var roles = await roleProvider.GetRoles(request.UserId);
        var configurable = NotificationTypes.ConfigurableFor(roles);

        var invalid = request.Preferences.Where(p => !configurable.Contains(p.Type)).Select(p => p.Type.ToString()).ToList();
        if (invalid.Count > 0)
            throw new ArgumentException($"These notification types can't be changed: {string.Join(", ", invalid)}.");

        // The last entry wins when a type is sent twice.
        var choices = request.Preferences
            .GroupBy(p => p.Type)
            .ToDictionary(g => g.Key, g => g.Last().PushEnabled);
        await preferenceRepository.Set(request.UserId, choices);

        var stored = (await preferenceRepository.GetForUser(request.UserId)).ToDictionary(p => p.Type, p => p.PushEnabled);
        return configurable
            .Select(type => new NotificationPreferenceDto { Type = type, PushEnabled = stored.GetValueOrDefault(type, true) })
            .ToList();
    }
}
