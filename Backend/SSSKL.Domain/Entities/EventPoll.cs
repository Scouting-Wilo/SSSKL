using Microsoft.AspNetCore.Identity;

namespace SSSKL.Domain.Entities;

/// <summary>
/// A date poll for planning an event: members answer Ja/Misschien/Nee per date option, then the creator (or an admin)
/// closes it, picks an option and creates the event from it.
/// </summary>
public class EventPoll : BaseModel
{
    public string Title { get; set; } = string.Empty;

    /// <summary>Plain text; empty when not given.</summary>
    public string Description { get; set; } = string.Empty;

    public string CreatorId { get; set; } = string.Empty;

    public ApplicationUser Creator { get; set; } = default!;

    /// <summary>After this moment (UTC) nobody can answer; null: answering stays open until the poll is closed.</summary>
    public DateTime? Deadline { get; set; }

    /// <summary>When the poll was closed; null while it is open.</summary>
    public DateTime? ClosedOn { get; set; }

    /// <summary>The option picked when the poll was closed.</summary>
    public Guid? ChosenOptionId { get; set; }

    /// <summary>The event created from the poll.</summary>
    public Guid? EventId { get; set; }

    public Event? Event { get; set; }

    /// <summary>When the reminder a day before the deadline was sent; null while it hasn't been.</summary>
    public DateTime? ReminderSentOn { get; set; }

    /// <summary>Who may see and answer the poll, like an event's required roles; empty: every member.</summary>
    public ICollection<IdentityRole> RequiredRoles { get; set; } = new List<IdentityRole>();

    public ICollection<EventPollOption> Options { get; set; } = new List<EventPollOption>();

    public bool IsClosed => ClosedOn.HasValue;

    /// <summary>Closed, or the deadline has passed: answers can't be given or changed.</summary>
    public bool IsVotingClosed(DateTime utcNow) => IsClosed || (Deadline is { } deadline && utcNow > deadline);
}
