using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Commands.RequestOrderCorrection;

/// <summary>A member asks an admin to take back one of their own orders.</summary>
public sealed record RequestOrderCorrectionCommand(Guid OrderId, string UserId, string Reason) : IRequest<OrderCorrectionDto>;
