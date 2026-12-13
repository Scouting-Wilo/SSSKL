namespace SSSKL.Domain.Entities;

/// <summary>
/// One money or admin action: who did what to which record, with the values before and after.
/// Names are copied and there are no foreign keys, so the log still reads correctly after users or
/// products are deleted. Entries are never changed; the nightly data retention cleanup deletes them after
/// the <c>RetentionAuditDays</c> global setting (default two years).
/// </summary>
public class AuditEntry : BaseModel
{
    /// <summary>The signed-in user who did it; null for the system (background jobs).</summary>
    public string? ActorId { get; set; }
    public string? ActorName { get; set; }

    /// <summary>One of <see cref="Constants.AuditActions"/>, e.g. <c>TopUp.Created</c>.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>The kind of record, e.g. <c>TopUp</c>, <c>User</c> or <c>GlobalSetting</c>.</summary>
    public string TargetType { get; set; } = string.Empty;
    public string? TargetId { get; set; }
    /// <summary>A readable name of the record (product name, setting key, user name).</summary>
    public string? TargetName { get; set; }

    /// <summary>The member whose saldo or account it concerns, so their history can be filtered.</summary>
    public string? TargetUserId { get; set; }
    public string? TargetUserName { get; set; }

    /// <summary>The effect on the member's saldo: positive for a top-up or a refund, negative when one is taken back.</summary>
    public decimal? Amount { get; set; }

    /// <summary>JSON of the changed values before and after; null when not applicable.</summary>
    public string? Before { get; set; }
    public string? After { get; set; }
}
