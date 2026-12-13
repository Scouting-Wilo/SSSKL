using System.Text.Json.Serialization;

namespace SSSKL.Domain.Entities;

/// <summary>A member's answer to one option of a poll; one per option and user.</summary>
public class EventPollVote
{
    public Guid OptionId { get; set; }

    public EventPollOption Option { get; set; } = default!;

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = default!;

    public EventPollAnswer Answer { get; set; }

    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Ja / Misschien / Nee. Stored as its number: never renumber.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EventPollAnswer>))]
public enum EventPollAnswer
{
    Yes = 0,
    Maybe = 1,
    No = 2
}
