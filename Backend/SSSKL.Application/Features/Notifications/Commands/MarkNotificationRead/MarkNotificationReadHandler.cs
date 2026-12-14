using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.MarkNotificationRead;

internal sealed class MarkNotificationReadHandler(INotificationRepository notificationRepository)
    : IRequestHandler<MarkNotificationReadCommand>
{
    public async ValueTask<Unit> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        await notificationRepository.MarkAsRead(request.Id, request.UserId);
        return Unit.Value;
    }
}
