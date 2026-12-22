using System.Text.Json.Serialization;

namespace SSSKL.Contracts.Dto.Api.v1;

[JsonConverter(typeof(JsonStringEnumConverter<CsvExportJobStatus>))]
public enum CsvExportJobStatus
{
    Pending,
    Running,
    Completed,
    Failed
}

public class CsvExportJobDto
{
    public Guid Id { get; set; }
    public CsvExportJobStatus Status { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string StartedByUserId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    /// <summary>The first club day exported (inclusive), or null for no lower bound.</summary>
    public DateOnly? From { get; set; }
    /// <summary>The last club day exported (inclusive), or null for no upper bound.</summary>
    public DateOnly? To { get; set; }
}
