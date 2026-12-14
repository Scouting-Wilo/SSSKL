using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Queries.GetUnreadNotificationCount;

internal sealed class GetUnreadNotificationCountHandler(INotificationRepository notificationRepository)
    : IRequestHandler<GetUnreadNotificationCountQuery, int>
{
    public async ValueTask<int> Handle(GetUnreadNotificationCountQuery request, CancellationToken cancellationToken) =>
        await notificationRepository.GetUnreadCount(request.UserId);
}
