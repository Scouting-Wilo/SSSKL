using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders.Queries.GetPersonalOrders;

internal sealed class GetPersonalOrdersHandler(
    IOrderRepository orderRepository,
    IOrderCorrectionRepository correctionRepository,
    IGlobalSettingRepository settings,
    TimeProvider timeProvider)
    : IRequestHandler<GetPersonalOrdersQuery, PaginationObject<OrderDto>>
{
    public async ValueTask<PaginationObject<OrderDto>> Handle(GetPersonalOrdersQuery request, CancellationToken cancellationToken)
    {
        var orders = await orderRepository.GetPersonal(request.Username, request.Skip, request.Take);
        var totalCount = await orderRepository.GetPersonalCount(request.Username);

        var window = await OrderSettings.GetSelfDeleteWindow(settings);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var corrections = orders.Count == 0
            ? new Dictionary<Guid, OrderCorrectionStatus>()
            : await correctionRepository.GetLatestStatusByOrderIds(orders.Select(o => o.Id));

        return new PaginationObject<OrderDto>
        {
            Items = orders.Select(o =>
            {
                var dto = o.ToDto();
                dto.CanDelete = OrderUndo.CanDeleteOwn(o, now, window);
                dto.CorrectionStatus = corrections.TryGetValue(o.Id, out var status) ? status.ToString() : null;
                return dto;
            }).ToList(),
            TotalCount = totalCount
        };
    }
}
