using System.Text.Json.Serialization;
using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Dto.Api;

/// <summary>A date poll as the viewing member sees it.</summary>
public class EventPollDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CreatorId { get; set; } = string.Empty;
    public string CreatorName { get; set; } = string.Empty;
    public string? CreatorProfilePictureUrl { get; set; }
    public DateTime CreatedOn { get; set; }

    /// <summary>After this moment (UTC) nobody can answer; null: no deadline.</summary>
    public DateTime? Deadline { get; set; }

    /// <summary>Who may see and answer the poll; empty: every member.</summary>
    public IList<string> RequiredRoles { get; set; } = new List<string>();

    /// <summary>The organiser closed the poll (see <see cref="ChosenOptionId"/>).</summary>
    public bool IsClosed { get; set; }
    public DateTime? ClosedOn { get; set; }

    /// <summary>Closed or past the deadline: answers can't be given or changed.</summary>
    public bool VotingClosed { get; set; }

    /// <summary>The option picked when the poll was closed.</summary>
    public Guid? ChosenOptionId { get; set; }

    /// <summary>The event created from the poll ("Evenement aangemaakt").</summary>
    public Guid? EventId { get; set; }

    /// <summary>The viewer may edit, close and delete the poll (the creator or an admin).</summary>
    public bool CanManage { get; set; }

    /// <summary>The viewer answered at least one option.</summary>
    public bool HasAnswered { get; set; }

    /// <summary>How many people answered at least one option.</summary>
    public int RespondentCount { get; set; }

    /// <summary>The options, by start.</summary>
    public List<EventPollOptionDto> Options { get; set; } = new();
}

public class EventPollOptionDto
{
    public Guid Id { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime? EndDateTime { get; set; }
    public int YesCount { get; set; }
    public int MaybeCount { get; set; }
    public int NoCount { get; set; }
    public List<EventResponseUserDto> YesUsers { get; set; } = new();
    public List<EventResponseUserDto> MaybeUsers { get; set; } = new();
    public List<EventResponseUserDto> NoUsers { get; set; } = new();

    /// <summary>The viewer's answer; null when they haven't answered this option.</summary>
    public EventPollAnswer? UserAnswer { get; set; }
}

/// <summary>Creates a poll, or replaces an open poll's details (update).</summary>
public class EventPollCreateDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime? Deadline { get; set; }
    public IList<string> RequiredRoles { get; set; } = new List<string>();
    public IList<EventPollOptionCreateDto> Options { get; set; } = new List<EventPollOptionCreateDto>();
}

public class EventPollOptionCreateDto
{
    /// <summary>On update: the existing option to keep (with its answers); null for a new option.</summary>
    public Guid? Id { get; set; }

    [JsonRequired]
    public DateTime StartDateTime { get; set; }

    public DateTime? EndDateTime { get; set; }
}

public class EventPollVoteDto
{
    [JsonRequired]
    public EventPollAnswer Answer { get; set; }
}

public class EventPollCloseDto
{
    /// <summary>The option the event will be planned on.</summary>
    [JsonRequired]
    public Guid OptionId { get; set; }
}
