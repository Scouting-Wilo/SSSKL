using System.Net.Mime;
using System.Text.Json.Serialization;
using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Dto.Api;

public class EventDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string CreatorName { get; set; } = string.Empty;
    public string? CreatorProfilePictureUrl { get; set; }
    public string CreatorId { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }
    public List<EventResponseUserDto> AcceptedUsers { get; set; } = new();
    public List<EventResponseUserDto> DeclinedUsers { get; set; } = new();

    /// <summary>Who answered "Misschien" (not in <see cref="AcceptedUsers"/> or <see cref="DeclinedUsers"/>).</summary>
    public List<EventResponseUserDto> MaybeUsers { get; set; } = new();

    /// <summary>Accepted or Declined; null without an answer and for "Misschien" (see <see cref="UserAnswer"/>).</summary>
    public EventResponseStatus? UserResponse { get; set; }

    /// <summary>The viewing user's answer: "yes", "maybe" or "no"; null: none yet.</summary>
    public string? UserAnswer { get; set; }

    /// <summary>The note the viewing user gave with their answer.</summary>
    public string? UserNote { get; set; }
    public string? LocationName { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public IList<string> RequiredRoles { get; set; } = new List<string>();

    /// <summary>Everyone who organises the event: the creator first, then the co-organisers.</summary>
    public List<EventResponseUserDto> Organisers { get; set; } = new();

    /// <summary>After this moment (UTC) nobody can respond or change their response; null: no deadline.</summary>
    public DateTime? ResponseDeadline { get; set; }

    /// <summary>The most people that can attend; null: no limit.</summary>
    public int? MaxAttendees { get; set; }

    /// <summary>The deadline has passed: responses can't be given or changed.</summary>
    public bool ResponsesClosed { get; set; }

    /// <summary>As many people accepted as <see cref="MaxAttendees"/> allows; only declining is still possible.</summary>
    public bool IsFull { get; set; }

    /// <summary>
    /// Only in the answer to a create: how many events it made (more than 1 for a repeating event; this is the first).
    /// </summary>
    public int? CreatedCount { get; set; }
}

public class EventCreateDto
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Stream? ImageContent { get; set; }
    public ContentType? ImageContentType { get; set; }
    // Nullable so a missing form field is caught by EventCreateDtoValidator instead of defaulting.
    public DateTime? StartDateTime { get; set; }
    public DateTime? EndDateTime { get; set; }
    public string? LocationName { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public IList<string> RequiredRoles { get; set; } = new List<string>();

    /// <summary>
    /// The organisers' user ids. The creator is always an organiser, whether listed or not. Left out (null), an
    /// update keeps the current organisers, so clients that don't know about organisers don't clear them.
    /// </summary>
    public IList<string>? OrganiserIds { get; set; }

    /// <summary>After this moment nobody can respond; null: no deadline.</summary>
    public DateTime? ResponseDeadline { get; set; }

    /// <summary>The most people that can attend; null: no limit.</summary>
    public int? MaxAttendees { get; set; }

    /// <summary>
    /// The closed date poll this event was planned with (create only). The poll gets linked to the new event;
    /// only the poll's creator or an admin may do so.
    /// </summary>
    public Guid? PollId { get; set; }

    /// <summary>
    /// Create only: "weekly", "biweekly" or "monthly" makes the same event again on every date until
    /// <see cref="RepeatUntil"/>, as separate events. Null or "none": just this one.
    /// </summary>
    public string? Repeat { get; set; }

    /// <summary>The last day (club time; a plain date like 2027-03-01) a repeat may fall on, at most a year on.</summary>
    public DateTime? RepeatUntil { get; set; }
}

public class EventResponseDto
{
    [JsonRequired]
    public EventResponseStatus Status { get; set; }
}

public class EventResponseUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string? ProfilePictureUrl { get; set; }

    /// <summary>The note they gave with their answer (responses only); null: none.</summary>
    public string? Note { get; set; }
}

/// <summary>An answer with "Misschien" and a note (PUT v1/events/{id}/answer).</summary>
public class EventAnswerDto
{
    /// <summary>"yes", "maybe" or "no".</summary>
    [JsonRequired]
    public string Answer { get; set; } = string.Empty;

    /// <summary>At most 140 characters; empty or null clears it.</summary>
    public string? Note { get; set; }
}

/// <summary>Something on an event's "wie neemt wat mee" list.</summary>
public class EventBringItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Who brings it; null: still open.</summary>
    public EventResponseUserDto? ClaimedBy { get; set; }
}

public class EventBringItemCreateDto
{
    public string Name { get; set; } = string.Empty;
}

/// <summary>The list and what the viewing user may do with it.</summary>
public class EventBringListDto
{
    public List<EventBringItemDto> Items { get; set; } = new();
    /// <summary>Organisers and admins add and remove items (and free a claimed one).</summary>
    public bool CanManage { get; set; }
}
