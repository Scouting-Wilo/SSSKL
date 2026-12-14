using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Orders.Commands.ResolveOrderCorrection;

internal sealed class ResolveOrderCorrectionHandler(
    IOrderCorrectionRepository correctionRepository,
    IOrderRepository orderRepository,
    IUserStatRepository userStatRepository,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<ResolveOrderCorrectionHandler> logger) : IRequestHandler<ResolveOrderCorrectionCommand>
{
    internal const int MaxNoteLength = 500;

    public async ValueTask<Unit> Handle(ResolveOrderCorrectionCommand request, CancellationToken cancellationToken)
    {
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note?.Length > MaxNoteLength)
            throw new ArgumentException($"De toelichting mag maximaal {MaxNoteLength} tekens zijn.");

        var correction = await correctionRepository.GetById(request.CorrectionId);
        if (correction.Status != OrderCorrectionStatus.Pending)
            throw new ConflictException("Dit correctieverzoek is al afgehandeld.");

        var status = request.Approve ? OrderCorrectionStatus.Approved : OrderCorrectionStatus.Rejected;
        // Mark it first, so two admins clicking at once can't refund the order twice.
        if (!await correctionRepository.Resolve(correction.Id, status, request.AdminId, note, timeProvider.GetUtcNow().UtcDateTime))
            throw new ConflictException("Dit correctieverzoek is al afgehandeld.");

        if (request.Approve && correction.OrderId is { } orderId)
        {
            try
            {
                await orderRepository.Delete(orderId);
            }
            catch (NotFoundException)
            {
                // An admin already deleted the order by hand; the member got the refund then.
                logger.LogInformation("Order of an approved correction was already deleted");
            }
            await userStatRepository.RecalculateByUserId(correction.UserId);
        }

        await auditLog.RecordAsync(new AuditRecord(
            request.Approve ? AuditActions.OrderCorrectionApproved : AuditActions.OrderCorrectionRejected,
            "OrderCorrection", correction.Id.ToString(), $"{correction.Amount} × {correction.ProductName}")
        {
            TargetUserId = correction.UserId,
            TargetUserName = correction.User?.UserName,
            Amount = request.Approve ? correction.Paid : null,
            Before = new { status = nameof(OrderCorrectionStatus.Pending), reason = correction.Reason, orderId = correction.OrderId },
            After = new { status = status.ToString(), note }
        }, cancellationToken);

        try
        {
            var product = $"{correction.Amount} × {correction.ProductName}";
            var message = request.Approve
                ? $"Je bestelling van {product} is teruggedraaid en je saldo is aangepast."
                : $"Je correctieverzoek voor {product} is afgewezen.";
            if (note != null) message += $" Toelichting: {note}";

            await userNotifier.NotifyAsync(
                correction.UserId,
                request.Approve ? "Correctie goedgekeurd" : "Correctie afgewezen",
                message,
                "/orders/personal",
                sendPush: true,
                type: NotificationType.Orders);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Notifying the member of a resolved order correction failed");
        }

        return Unit.Value;
    }
}
