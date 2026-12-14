using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Orders.Queries.GetOrderCorrections;

internal sealed class GetOrderCorrectionsHandler(IOrderCorrectionRepository correctionRepository)
    : IRequestHandler<GetOrderCorrectionsQuery, PaginationObject<OrderCorrectionDto>>
{
    public async ValueTask<PaginationObject<OrderCorrectionDto>> Handle(GetOrderCorrectionsQuery request, CancellationToken cancellationToken)
    {
        var skip = Math.Max(0, request.Skip);
        var take = request.Take is > 0 and <= 100 ? request.Take : 15;

        var items = await correctionRepository.GetPaged(request.Status, skip, take);
        var total = await correctionRepository.GetCount(request.Status);

        return new PaginationObject<OrderCorrectionDto>
        {
            Items = items.Select(c => c.ToDto()).ToList(),
            TotalCount = total
        };
    }
}
