namespace SSSKL.Domain.Entities;

/// <summary>
/// Lootjes trekken: members join, the organiser draws, and every participant gets one other participant to buy a
/// present for. Who drew whom is only shown to the one who drew (<see cref="GiftDrawParticipant.RecipientId"/>).
/// </summary>
public class GiftDraw : BaseModel
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;
    /// <summary>Fewer than three makes it obvious who drew whom.</summary>
    public const int MinParticipants = 3;
    /// <summary>Enough for the whole club.</summary>
    public const int MaxParticipants = 200;
    public const decimal MaxBudget = 1000m;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>What a present may cost, in euros.</summary>
    public decimal? Budget { get; set; }
    /// <summary>The day the presents are handed out (club day).</summary>
    public DateOnly? ExchangeOn { get; set; }

    public string CreatedById { get; set; } = string.Empty;
    public ApplicationUser? CreatedBy { get; set; }

    /// <summary>When the lots were drawn (UTC); null while members can still join.</summary>
    public DateTime? DrawnOn { get; set; }
}
