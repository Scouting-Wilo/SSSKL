using System.Text.Json.Serialization;

namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A gift draw (lootjes trekken) as one member sees it: only their own lot, never anyone else's.</summary>
public class GiftDrawDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>What a present may cost, in euros.</summary>
    public decimal? Budget { get; set; }
    /// <summary>The day the presents are handed out.</summary>
    public DateOnly? ExchangeOn { get; set; }
    public DateTime CreatedOn { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    /// <summary>When the lots were drawn; null while members can still join or leave.</summary>
    public DateTime? DrawnOn { get; set; }
    public bool IsDrawn { get; set; }
    public int ParticipantCount { get; set; }
    public bool IsParticipant { get; set; }
    /// <summary>The organiser or an admin: may edit, add and remove participants, draw, undo the draw and delete.</summary>
    public bool CanManage { get; set; }
    /// <summary>The user's own wish list (only when they take part).</summary>
    public string? MyWishlist { get; set; }
    /// <summary>Whom the user drew, with that member's wish list; null before the draw or when they don't take part.</summary>
    public GiftDrawMemberDto? Recipient { get; set; }
    /// <summary>Everyone who takes part, by name (wish lists left out).</summary>
    public List<GiftDrawMemberDto> Participants { get; set; } = [];
}

public class GiftDrawMemberDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? ProfilePictureUrl { get; set; }
    public bool HasWishlist { get; set; }
    /// <summary>Only filled in for <see cref="GiftDrawDto.Recipient"/>.</summary>
    public string? Wishlist { get; set; }
}

public class GiftDrawCreateDto
{
    [JsonRequired]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? Budget { get; set; }
    public DateOnly? ExchangeOn { get; set; }
    /// <summary>The organiser takes part too (default).</summary>
    public bool Join { get; set; } = true;
}

public class GiftDrawUpdateDto
{
    [JsonRequired]
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? Budget { get; set; }
    public DateOnly? ExchangeOn { get; set; }
}

public class GiftDrawWishlistDto
{
    public string? Wishlist { get; set; }
}

public class GiftDrawParticipantAddDto
{
    [JsonRequired]
    public string UserId { get; set; } = string.Empty;
}
