namespace SSSKL.Domain.Entities;

/// <summary>A date (and time) members can answer in an <see cref="EventPoll"/>.</summary>
public class EventPollOption : BaseModel
{
    public Guid PollId { get; set; }

    public EventPoll Poll { get; set; } = default!;

    public DateTime StartDateTime { get; set; }

    /// <summary>Null: only a start.</summary>
    public DateTime? EndDateTime { get; set; }

    public ICollection<EventPollVote> Votes { get; set; } = new List<EventPollVote>();
}
