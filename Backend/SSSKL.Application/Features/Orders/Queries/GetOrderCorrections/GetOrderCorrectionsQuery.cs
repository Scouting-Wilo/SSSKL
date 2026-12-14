using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders.Queries.GetOrderCorrections;

/// <summary>Correction requests for admins, newest first; all statuses when <paramref name="Status"/> is null.</summary>
public sealed record GetOrderCorrectionsQuery(OrderCorrectionStatus? Status, int Skip, int Take)
    : IRequest<PaginationObject<OrderCorrectionDto>>;
