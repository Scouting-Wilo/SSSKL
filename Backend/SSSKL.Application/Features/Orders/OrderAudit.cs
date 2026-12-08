using SSSKL.Application.Shared;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders;

/// <summary>Audit records of order changes; deleting an order refunds it, so the amount is what the member got back.</summary>
internal static class OrderAudit
{
    public static AuditRecord Removed(string action, Order order) =>
        new(action, "Order", order.Id.ToString(), $"{order.Amount} × {order.ProductNaam}")
        {
            TargetUserId = order.User?.Id,
            TargetUserName = order.User?.UserName,
            Amount = order.Paid,
            Before = new
            {
                product = order.ProductNaam,
                amount = order.Amount,
                paid = order.Paid,
                createdOn = order.CreatedOn,
                placedById = order.PlacedById
            }
        };
}
