using MediatR;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Orders.Commands.DeleteOrder;

internal sealed class DeleteOrderHandler(
    IOrderRepository orderRepository,
    IUserStatRepository userStatRepository,
    IGlobalSettingRepository settings,
    TimeProvider timeProvider)
    : IRequestHandler<DeleteOrderCommand>
{
    public async Task Handle(DeleteOrderCommand request, CancellationToken cancellationToken)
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
    }
}
