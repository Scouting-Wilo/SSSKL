namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>An audit log entry as admins see it. <c>Before</c>/<c>After</c> are JSON objects as text.</summary>
public class AuditEntryDto
{
    public Guid Id { get; set; }
    public DateTime CreatedOn { get; set; }
    public string? ActorId { get; set; }
    public string? ActorName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string? TargetId { get; set; }
    public string? TargetName { get; set; }
    public string? TargetUserId { get; set; }
    public string? TargetUserName { get; set; }
    public decimal? Amount { get; set; }
    public string? Before { get; set; }
    public string? After { get; set; }
}
