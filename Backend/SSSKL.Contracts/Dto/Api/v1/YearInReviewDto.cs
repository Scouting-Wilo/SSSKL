namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>Whether the Jaaroverzicht can be opened now, and for which year.</summary>
public class YearInReviewStatusDto
{
    /// <summary>The signed-in member can open it (members: while it's live; admins: always, as a preview).</summary>
    public bool Available { get; set; }

    /// <summary>The year it covers; null when it isn't available.</summary>
    public int? Year { get; set; }

    /// <summary>The go-live day (yyyy-MM-dd) admins set; null when not scheduled.</summary>
    public string? LiveOn { get; set; }

    /// <summary>The last day it can be opened (yyyy-MM-dd); null when not scheduled.</summary>
    public string? AvailableUntil { get; set; }

    /// <summary>Only an admin's preview: members can't open it (yet, or any more).</summary>
    public bool IsPreview { get; set; }
}

/// <summary>A member's year in numbers: the Jaaroverzicht cards and the "Dit jaar" statistics.</summary>
public class YearInReviewDto
{
    public int Year { get; set; }
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Order lines (one per product per order).</summary>
    public int TotalOrders { get; set; }
    public int TotalItems { get; set; }
    public decimal TotalSpent { get; set; }
    public decimal TotalTopUp { get; set; }

    /// <summary>Evenings (06:00 to 06:00, club time) with at least one order.</summary>
    public int ActiveDays { get; set; }

    /// <summary>The most ordered products (by items), most first; at most 3.</summary>
    public List<YearInReviewProductDto> TopProducts { get; set; } = new();

    /// <summary>The most evenings in a row with an order.</summary>
    public int LongestStreak { get; set; }
    public string? LongestStreakFrom { get; set; }
    public string? LongestStreakTo { get; set; }

    /// <summary>The evening with the most items; null without orders.</summary>
    public YearInReviewEveningDto? BusiestEvening { get; set; }

    public int EventsAttended { get; set; }

    /// <summary>Your quote with the most votes; null when you weren't quoted that year.</summary>
    public YearInReviewQuoteDto? BestQuote { get; set; }

    /// <summary>Your place among everyone who ordered that year, by items; null without orders.</summary>
    public int? Rank { get; set; }
    public int RankOf { get; set; }
}

public class YearInReviewProductDto
{
    public string Name { get; set; } = string.Empty;
    public int Items { get; set; }
    public decimal Spent { get; set; }
    public string? ImageUrl { get; set; }
}

public class YearInReviewEveningDto
{
    /// <summary>The evening's day (yyyy-MM-dd); orders after midnight count for the evening before.</summary>
    public string Date { get; set; } = string.Empty;
    public int Items { get; set; }
    public decimal Spent { get; set; }
}

public class YearInReviewQuoteDto
{
    public Guid Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Votes { get; set; }
}
