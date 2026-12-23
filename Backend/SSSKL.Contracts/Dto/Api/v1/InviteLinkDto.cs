namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>An invite link as the admin page shows it.</summary>
public class InviteLinkDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime CreatedOn { get; set; }
    public DateTime ExpiresOn { get; set; }
    public int? MaxUses { get; set; }
    public int UseCount { get; set; }
    public DateTime? RevokedOn { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    /// <summary>Not revoked, not expired and not used up.</summary>
    public bool IsActive { get; set; }
}

public class InviteLinkCreateDto
{
    /// <summary>How long it works: 1–30 days.</summary>
    public int ValidDays { get; set; } = 7;
    /// <summary>At most this many accounts (1–500); null: no limit.</summary>
    public int? MaxUses { get; set; }
    public string? Note { get; set; }
}

/// <summary>What the registration page learns about a link (anonymous).</summary>
public class InviteLinkCheckDto
{
    public bool Valid { get; set; }
    public DateTime? ExpiresOn { get; set; }
}
