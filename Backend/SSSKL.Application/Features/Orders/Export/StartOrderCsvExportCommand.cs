using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Orders.Export;

/// <summary>Starts an order CSV export of the orders placed from <paramref name="From"/> up to and including <paramref name="To"/> (club days; null is no limit).</summary>
public sealed record StartOrderCsvExportCommand(string StartedByUserId, DateOnly? From = null, DateOnly? To = null)
    : IRequest<StartOrderCsvExportResult>;

/// <summary>The export job, and whether this request started it.</summary>
/// <param name="Started">False when another export was still running; <paramref name="Job"/> is then that export.</param>
public sealed record StartOrderCsvExportResult(CsvExportJobDto Job, bool Started);
