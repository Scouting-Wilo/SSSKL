using Mediator;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Notifications.Commands.UpdateNotificationPreferences;

/// <summary>Stores the given choices; types left out keep theirs. Returns all preferences afterwards.</summary>
public sealed record UpdateNotificationPreferencesCommand(string UserId, IList<NotificationPreferenceDto> Preferences)
    : IRequest<IList<NotificationPreferenceDto>>;
