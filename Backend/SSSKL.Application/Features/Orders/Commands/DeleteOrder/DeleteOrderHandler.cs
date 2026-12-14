using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Orders.Commands.DeleteOrder;

internal sealed class DeleteOrderHandler(
    IOrderRepository orderRepository,
    IUserStatRepository userStatRepository,
    IGlobalSettingRepository settings,
    TimeProvider timeProvider,
    IAuditLog auditLog)
    : IRequestHandler<DeleteOrderCommand>
{
    public async ValueTask<Unit> Handle(DeleteOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetById(request.Id);

        if (!request.IsAdmin)
        {
            if (!string.Equals(order.User?.Id, request.UserId, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Only admins can delete orders of other users");

            // Deleting refunds the order, so members can only do it themselves for a while; after that
            // they ask an admin for a correction.
            var window = await OrderSettings.GetSelfDeleteWindow(settings);
            if (!OrderUndo.CanDeleteOwn(order, timeProvider.GetUtcNow().UtcDateTime, window))
                throw new UnauthorizedAccessException(
                    "Deze bestelling kun je niet meer zelf verwijderen. Vraag een correctie aan.");
        }

        await orderRepository.Delete(request.Id);
        await userStatRepository.RecalculateByUserId(order.User!.Id);
        await auditLog.RecordAsync(OrderAudit.Removed(AuditActions.OrderDeleted, order), cancellationToken);

        return Unit.Value;
    }
}
