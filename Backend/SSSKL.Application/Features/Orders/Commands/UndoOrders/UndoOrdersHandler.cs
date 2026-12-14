using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Orders.Commands.UndoOrders;

internal sealed class UndoOrdersHandler(
    IOrderRepository orderRepository,
    IUserStatRepository userStatRepository,
    IApplicationUserRepository applicationUserRepository,
    IUserNotifier userNotifier,
    IGlobalSettingRepository settings,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<UndoOrdersHandler> logger) : IRequestHandler<UndoOrdersCommand>
{
    public async ValueTask<Unit> Handle(UndoOrdersCommand request, CancellationToken cancellationToken)
    {
        var ids = request.OrderIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0)
            throw new ArgumentException("No orders to undo");

        var orders = await orderRepository.GetByIds(ids);
        if (orders.Count != ids.Count)
            throw new NotFoundException("Order not found");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var selfDeleteWindow = request.IsAdmin ? TimeSpan.Zero : await OrderSettings.GetSelfDeleteWindow(settings);
        if (orders.Any(o => !OrderUndo.CanUndo(o, request.UserId, request.IsAdmin, now, selfDeleteWindow)))
            throw new UnauthorizedAccessException("These orders can no longer be undone");

        foreach (var order in orders)
        {
            await orderRepository.Delete(order.Id);
            await auditLog.RecordAsync(OrderAudit.Removed(AuditActions.OrderUndone, order), cancellationToken);
        }

        var userIds = orders.Select(o => o.User.Id).Distinct().ToList();
        foreach (var userId in userIds)
        {
            await userStatRepository.RecalculateByUserId(userId);
        }

        // The other people on the order were told someone ordered for them; tell them it was undone.
        var others = userIds.Where(id => !string.Equals(id, request.UserId, StringComparison.OrdinalIgnoreCase)).ToList();
        if (others.Count > 0 && request.NotifyOthers && !request.IsAdmin)
        {
            try
            {
                var actingUser = await applicationUserRepository.GetById(request.UserId);
                var products = string.Join(", ", orders.Select(o => o.ProductNaam).Distinct());
                await userNotifier.NotifyManyAsync(
                    others,
                    "Bestelling ongedaan gemaakt",
                    $"{actingUser?.FullName ?? "Iemand"} heeft de bestelling van {products} ongedaan gemaakt.",
                    "/orders/personal");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The orders are already refunded; a failed notification must not report the undo as failed.
                logger.LogError(ex, "Undo notifications failed after the orders were deleted");
            }
        }

        return Unit.Value;
    }
}
