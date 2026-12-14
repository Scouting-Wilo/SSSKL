using Mediator;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Notifications.Queries.GetNotificationPreferences;

/// <summary>Every notification type the user can turn push off for, with their choice.</summary>
public sealed record GetNotificationPreferencesQuery(string UserId) : IRequest<IList<NotificationPreferenceDto>>;
