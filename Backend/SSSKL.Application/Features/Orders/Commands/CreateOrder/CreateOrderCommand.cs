using MediatR;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Commands.CreateOrder;

/// <summary>Places an order for one or more users.</summary>
/// <param name="ActingUserId">The user placing the order; the other users on it get a notification. Null for kiosks.</param>
/// <param name="PlacedById">The account placing the order (kiosks too); it may undo the orders for a short while.</param>
public sealed record CreateOrderCommand(OrderSubmitDto Order, string? ActingUserId, string? PlacedById = null) : IRequest<OrderPlacedDto>;
