namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The "Vandaag" strip on the POS and the app's Kassa: what's on today and what still needs an answer.</summary>
public class TodayDto
{
    /// <summary>Today in the club's time zone (yyyy-MM-dd), so clients can remember a dismissal per day.</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>The events the user may see that still run today (not yet ended, starting before midnight), by start.</summary>
    public List<EventDto> Events { get; set; } = new();

    /// <summary>Date polls the user may answer and hasn't answered yet, soonest deadline first.</summary>
    public List<EventPollDto> OpenPolls { get; set; } = new();

    /// <summary>Members whose birthday is today (those who added one). Older clients ignore it.</summary>
    public List<BirthdayMemberDto> Birthdays { get; set; } = new();
}
