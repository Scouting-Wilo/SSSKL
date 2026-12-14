using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.MarkAllNotificationsRead;

internal sealed class MarkAllNotificationsReadHandler(INotificationRepository notificationRepository)
    : IRequestHandler<MarkAllNotificationsReadCommand>
{
    public async ValueTask<Unit> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        await notificationRepository.MarkAllAsRead(request.UserId);
        return Unit.Value;
    }
}
