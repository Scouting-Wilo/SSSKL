namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The period of an order CSV export: club days (Europe/Amsterdam), both inclusive. A missing bound means no limit on that side.</summary>
public class OrderCsvExportRequestDto
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}
