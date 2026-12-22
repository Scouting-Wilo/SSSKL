using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events;

public static class EventMappings
{
    /// <summary>Maps an event to its DTO.</summary>
    /// <param name="userId">The viewing user; fills <see cref="EventDto.UserResponse"/> when set.</param>
    /// <summary>
    /// The event as <paramref name="userId"/> sees it. Without a signed-in user (the anonymous public list and
    /// event page) the responses are left out: who answered, and their notes, are for members only.
    /// </summary>
    public static EventDto ToDto(this Event e, string? userId)
    {
        var signedIn = userId != null;
        var dto = new EventDto
        {
            Id = e.Id,
            Title = e.Title,
            Description = e.Description,
            ImageUrl = e.Image != null ? $"/api/v1/blob/event/image/{e.Image.Id}" : null,
            StartDateTime = e.StartDateTime,
            EndDateTime = e.EndDateTime,
            CreatorName = e.Creator?.FullName ?? "Unknown",
            CreatorProfilePictureUrl = e.Creator?.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{e.Creator.ProfileImageId}" : null,
            CreatorId = e.CreatorId,
            CreatedOn = e.CreatedOn,
            LocationName = e.LocationName,
            Latitude = e.Latitude,
            Longitude = e.Longitude,
            AcceptedUsers = signedIn ? MapResponses(e, EventResponseStatus.Accepted) : [],
            DeclinedUsers = signedIn ? MapResponses(e, EventResponseStatus.Declined) : [],
            MaybeUsers = signedIn ? MapResponses(e, EventResponseStatus.Maybe) : [],
            RequiredRoles = e.RequiredRoles?.Select(r => r.Name ?? string.Empty).ToList() ?? new List<string>(),
            Organisers = MapOrganisers(e),
            ResponseDeadline = e.ResponseDeadline,
            MaxAttendees = e.MaxAttendees,
            ResponsesClosed = e.IsResponseClosed(DateTime.UtcNow),
            IsFull = e.IsFull
        };

        if (signedIn)
        {
            var own = e.Responses.FirstOrDefault(r => r.UserId == userId);
            // v1's enum knows Accepted and Declined only: "Misschien" is UserAnswer alone.
            dto.UserResponse = own?.Status is EventResponseStatus.Maybe ? null : own?.Status;
            dto.UserAnswer = own == null ? null : ToAnswer(own.Status);
            dto.UserNote = own?.Note;
        }

        return dto;
    }

    private static List<EventResponseUserDto> MapOrganisers(Event e)
    {
        var organisers = new List<EventResponseUserDto> { ToUserDto(e.CreatorId, e.Creator) };
        organisers.AddRange(e.Organisers
            .Where(o => o.UserId != e.CreatorId)
            .Select(o => ToUserDto(o.UserId, o.User))
            .OrderBy(o => o.UserName, StringComparer.CurrentCultureIgnoreCase));
        return organisers;
    }

    private static EventResponseUserDto ToUserDto(string userId, ApplicationUser? user) => new()
    {
        UserId = userId,
        UserName = user?.FullName ?? "Unknown",
        ProfilePictureUrl = user?.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{user.ProfileImageId}" : null
    };

    private static List<EventResponseUserDto> MapResponses(Event e, EventResponseStatus status) =>
        e.Responses
            .Where(r => r.Status == status)
            .Select(r =>
            {
                var user = ToUserDto(r.UserId, r.User);
                user.Note = r.Note;
                return user;
            })
            .ToList();

    public const string AnswerYes = "yes";
    public const string AnswerMaybe = "maybe";
    public const string AnswerNo = "no";

    public static string ToAnswer(EventResponseStatus status) => status switch
    {
        EventResponseStatus.Accepted => AnswerYes,
        EventResponseStatus.Maybe => AnswerMaybe,
        _ => AnswerNo,
    };

    /// <summary>"yes", "maybe" or "no" (any case); null for anything else.</summary>
    public static EventResponseStatus? FromAnswer(string? answer) => answer?.Trim().ToLowerInvariant() switch
    {
        AnswerYes => EventResponseStatus.Accepted,
        AnswerMaybe => EventResponseStatus.Maybe,
        AnswerNo => EventResponseStatus.Declined,
        _ => null,
    };

    public static EventBringItemDto ToDto(this EventBringItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        ClaimedBy = item.ClaimedById == null ? null : ToUserDto(item.ClaimedById, item.ClaimedBy),
    };
}
