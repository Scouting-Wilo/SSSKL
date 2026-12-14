using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Export;

internal sealed class GetOrderCsvExportStatusHandler(OrderCsvExportJob exportJob)
    : IRequestHandler<GetOrderCsvExportStatusQuery, CsvExportJobDto?>
{
    public async ValueTask<CsvExportJobDto?> Handle(GetOrderCsvExportStatusQuery request, CancellationToken cancellationToken) =>
        await Task.FromResult(exportJob.GetStatus(request.JobId));
}
