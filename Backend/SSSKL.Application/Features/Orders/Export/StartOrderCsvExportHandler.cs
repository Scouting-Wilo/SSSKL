using Mediator;

namespace SSSKL.Application.Features.Orders.Export;

internal sealed class StartOrderCsvExportHandler(OrderCsvExportJob exportJob)
    : IRequestHandler<StartOrderCsvExportCommand, StartOrderCsvExportResult>
{
    public ValueTask<StartOrderCsvExportResult> Handle(StartOrderCsvExportCommand request, CancellationToken cancellationToken)
    {
        if (request.From is { } from && request.To is { } to && to < from)
            throw new ArgumentException("De einddatum ligt vóór de begindatum.");

        var (job, started) = exportJob.StartExport(request.StartedByUserId, new OrderCsvExportPeriod(request.From, request.To));
        return ValueTask.FromResult(new StartOrderCsvExportResult(job, started));
    }
}
