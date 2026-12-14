using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.SaldoTransfers.Queries.GetPersonalSaldoTransfers;

internal sealed class GetPersonalSaldoTransfersHandler(ISaldoTransferRepository repository)
    : IRequestHandler<GetPersonalSaldoTransfersQuery, PaginationObject<SaldoTransferDto>>
{
    public const int MaxTake = 100;

    public async ValueTask<PaginationObject<SaldoTransferDto>> Handle(GetPersonalSaldoTransfersQuery request, CancellationToken cancellationToken)
    {
        var skip = Math.Max(0, request.Skip);
        var take = Math.Clamp(request.Take, 1, MaxTake);
        var items = await repository.GetPersonal(request.UserId, skip, take);
        var count = await repository.GetPersonalCount(request.UserId);

        return new PaginationObject<SaldoTransferDto>
        {
            Items = items.Select(t => t.ToDto(request.UserId)).ToList(),
            TotalCount = count
        };
    }
}
