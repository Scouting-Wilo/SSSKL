using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events;

public static class EventMappings
{
    /// <summary>Maps an event to its DTO.</summary>
    /// <param name="userId">The viewing user; fills <see cref="EventDto.UserResponse"/> when set.</param>
    public static EventDto ToDto(this Event e, string? userId)
    {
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
            AcceptedUsers = MapResponses(e, EventResponseStatus.Accepted),
            DeclinedUsers = MapResponses(e, EventResponseStatus.Declined),
            RequiredRoles = e.RequiredRoles?.Select(r => r.Name ?? string.Empty).ToList() ?? new List<string>(),
            Organisers = MapOrganisers(e),
            ResponseDeadline = e.ResponseDeadline,
            MaxAttendees = e.MaxAttendees,
            ResponsesClosed = e.IsResponseClosed(DateTime.UtcNow),
            IsFull = e.IsFull
        };

        if (userId != null)
        {
            dto.UserResponse = e.Responses.FirstOrDefault(r => r.UserId == userId)?.Status;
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
            .Select(r => ToUserDto(r.UserId, r.User))
            .ToList();
}
