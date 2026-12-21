namespace SSSKL.Domain.Entities;

/// <summary>A product a member would like the bar to sell. Other members upvote it; admins see the ranking.</summary>
public class ProductWish : BaseModel
{
    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 300;

    public string Name { get; set; } = string.Empty;
    public string? Note { get; set; }

    public string CreatedById { get; set; } = string.Empty;
    public ApplicationUser? CreatedBy { get; set; }

    public ProductWishStatus Status { get; set; } = ProductWishStatus.Open;
    /// <summary>When an admin last changed the status (UTC).</summary>
    public DateTime? StatusChangedOn { get; set; }
}

public enum ProductWishStatus
{
    Open = 0,
    /// <summary>The bar sells it now.</summary>
    Added = 1,
    Declined = 2,
}
