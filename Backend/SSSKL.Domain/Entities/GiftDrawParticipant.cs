namespace SSSKL.Domain.Entities;

/// <summary>A member taking part in a <see cref="GiftDraw"/> (once per draw).</summary>
public class GiftDrawParticipant : BaseModel
{
    public const int MaxWishlistLength = 500;

    public Guid GiftDrawId { get; set; }
    public GiftDraw GiftDraw { get; set; } = null!;

    public string UserId { get; set; } = null!;
    public ApplicationUser? User { get; set; }

    /// <summary>Gift ideas, only shown to the participant who drew this one.</summary>
    public string? Wishlist { get; set; }

    /// <summary>Who this participant drew; null until the draw. Secret: only this participant sees it.</summary>
    public string? RecipientId { get; set; }
    public ApplicationUser? Recipient { get; set; }
}
