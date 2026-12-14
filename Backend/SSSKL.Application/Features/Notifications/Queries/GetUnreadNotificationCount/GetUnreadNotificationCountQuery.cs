using Mediator;

namespace SSSKL.Application.Features.Notifications.Queries.GetUnreadNotificationCount;

public sealed record GetUnreadNotificationCountQuery(string UserId) : IRequest<int>;
