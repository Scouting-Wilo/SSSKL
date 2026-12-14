using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Export;

internal sealed class StartOrderCsvExportHandler(OrderCsvExportJob exportJob)
    : IRequestHandler<StartOrderCsvExportCommand, StartOrderCsvExportResult>
{
    public ValueTask<StartOrderCsvExportResult> Handle(StartOrderCsvExportCommand request, CancellationToken cancellationToken)
    {
        var (job, started) = exportJob.StartExport(request.StartedByUserId);
        return ValueTask.FromResult(new StartOrderCsvExportResult(job, started));
    }
}
