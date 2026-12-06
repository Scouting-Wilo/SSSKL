using MediatR;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Queries.GetOrderInitialize;

/// <param name="UserId">The signed-in user, for <see cref="OrderInitializeDto.FrequentProductIds"/>; null leaves that empty.</param>
public sealed record GetOrderInitializeQuery(string? UserId = null) : IRequest<OrderInitializeDto>;
