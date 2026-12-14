using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Commands.CreateOrder;

/// <summary>Places an order for one or more users.</summary>
/// <param name="ActingUserId">The user placing the order; the other users on it get a notification. Null for kiosks.</param>
/// <param name="PlacedById">The account placing the order (kiosks too); it may undo the orders for a short while.</param>
/// <param name="IdempotencyKey">The client's <c>Idempotency-Key</c>: a repeat of the same request returns the first result.</param>
public sealed record CreateOrderCommand(OrderSubmitDto Order, string? ActingUserId, string? PlacedById = null, string? IdempotencyKey = null)
    : IRequest<OrderPlacedDto>;
