using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Notifications.Commands.SendCustomNotification;

internal sealed class SendCustomNotificationHandler(IUserNotifier userNotifier, IAuditLog auditLog)
    : IRequestHandler<SendCustomNotificationCommand>
{
    public async ValueTask<Unit> Handle(SendCustomNotificationCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Notification;
        // Fan-out targets every user; otherwise only the listed ones
        var userIds = dto.FanOut ? null : dto.UserIds ?? [];
        await userNotifier.NotifyManyAsync(userIds, dto.Title, dto.Message, dto.LinkUri, dto.SendPush);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.NotificationSent, "Notification", null, dto.Title)
        {
            After = new
            {
                title = dto.Title,
                message = dto.Message,
                linkUri = dto.LinkUri,
                sendPush = dto.SendPush,
                recipients = userIds == null ? "all" : userIds.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            }
        }, cancellationToken);

        return Unit.Value;
    }
}
