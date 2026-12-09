namespace SSSKL.Application.Shared;

/// <summary>Records money and admin actions in the audit log, with the signed-in user as the actor.</summary>
public interface IAuditLog
{
    /// <summary>
    /// Best effort: the action already happened, so a failure is logged and never thrown
    /// (except cancellation).
    /// </summary>
    Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default);
}

/// <summary>What to record. <see cref="Before"/> and <see cref="After"/> are serialized to JSON.</summary>
public sealed record AuditRecord(string Action, string TargetType, string? TargetId = null, string? TargetName = null)
{
    public string? TargetUserId { get; init; }
    public string? TargetUserName { get; init; }
    public decimal? Amount { get; init; }
    public object? Before { get; init; }
    public object? After { get; init; }
}
