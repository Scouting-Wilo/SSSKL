namespace SSSKL.Domain.Entities;

/// <summary>A member's upvote on a <see cref="ProductWish"/> (one per member).</summary>
public class ProductWishVote : BaseModel
{
    public Guid ProductWishId { get; set; }
    public ProductWish ProductWish { get; set; } = null!;

    public string UserId { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
