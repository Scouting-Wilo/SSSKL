namespace SSSKL.Domain.Entities;

/// <summary>
/// A link (and QR code) an admin hands out, e.g. at an opkomst: accounts registered with it get the User role
/// straight away instead of waiting for approval. Still with Turnstile and email confirmation.
/// </summary>
public class InviteLink : BaseModel
{
    public const int CodeLength = 32;
    public const int MaxNoteLength = 100;
    public const int MaxValidDays = 30;
    public const int MaxUsesLimit = 500;

    /// <summary>The random part of the link (URL-safe).</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>What it is for, e.g. "Opkomst 10 januari".</summary>
    public string? Note { get; set; }
    /// <summary>Until when it works (UTC).</summary>
    public DateTime ExpiresOn { get; set; }
    /// <summary>How many accounts it may create; null: no limit until it expires.</summary>
    public int? MaxUses { get; set; }
    public int UseCount { get; set; }
    /// <summary>When an admin switched it off early (UTC).</summary>
    public DateTime? RevokedOn { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    /// <summary>A copy of the admin's name (no foreign key, like the audit log).</summary>
    public string CreatedByName { get; set; } = string.Empty;

    public bool IsUsable(DateTime nowUtc) =>
        RevokedOn == null && ExpiresOn > nowUtc && (MaxUses == null || UseCount < MaxUses);
}
