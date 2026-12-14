using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Orders.Commands.RequestOrderCorrection;

internal sealed class RequestOrderCorrectionHandler(
    IOrderRepository orderRepository,
    IOrderCorrectionRepository correctionRepository,
    IRoleRepository roleRepository,
    IUserNotifier userNotifier,
    ILogger<RequestOrderCorrectionHandler> logger) : IRequestHandler<RequestOrderCorrectionCommand, OrderCorrectionDto>
{
    internal const int MaxReasonLength = 500;

    public async ValueTask<OrderCorrectionDto> Handle(RequestOrderCorrectionCommand request, CancellationToken cancellationToken)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0)
            throw new ArgumentException("Geef aan wat er niet klopt aan deze bestelling.");
        if (reason.Length > MaxReasonLength)
            throw new ArgumentException($"De toelichting mag maximaal {MaxReasonLength} tekens zijn.");

        var order = await orderRepository.GetById(request.OrderId);
        if (!string.Equals(order.User?.Id, request.UserId, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("You can only ask for corrections of your own orders");

        var latest = await correctionRepository.GetLatestStatusByOrderIds([order.Id]);
        if (latest.TryGetValue(order.Id, out var status) && status == OrderCorrectionStatus.Pending)
            throw new ConflictException("Voor deze bestelling loopt al een correctieverzoek.");

        var correction = new OrderCorrection
        {
            OrderId = order.Id,
            UserId = order.User!.Id,
            ProductName = order.ProductNaam,
            Amount = order.Amount,
            Paid = order.Paid,
            OrderCreatedOn = order.CreatedOn,
            Reason = reason
        };
        await correctionRepository.Create(correction);
        correction.User = order.User;

        try
        {
            var adminIds = await roleRepository.GetUserIdsInRoles([Roles.Admin]);
            await userNotifier.NotifyManyAsync(
                adminIds,
                "Correctieverzoek",
                $"{order.User?.FullName ?? "Een lid"} vraagt om {order.Amount} × {order.ProductNaam} terug te draaien: {reason}",
                "/admin/orders",
                sendPush: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The request is saved and shows on the admin page; a failed notification must not fail it.
            logger.LogError(ex, "Notifying admins of an order correction request failed");
        }

        return correction.ToDto();
    }
}
