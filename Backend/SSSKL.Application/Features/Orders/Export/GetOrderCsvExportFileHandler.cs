using Mediator;

namespace SSSKL.Application.Features.Orders.Export;

internal sealed class GetOrderCsvExportFileHandler(OrderCsvExportJob exportJob)
    : IRequestHandler<GetOrderCsvExportFileQuery, CsvExportFile?>
{
    public async ValueTask<CsvExportFile?> Handle(GetOrderCsvExportFileQuery request, CancellationToken cancellationToken) =>
        await Task.FromResult(exportJob.GetCsv(request.JobId));
}
