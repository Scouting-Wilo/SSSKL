using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.EventPolls;

public static class EventPollMappings
{
    /// <summary>Maps a poll (with options, votes and their users) as <paramref name="userId"/> sees it.</summary>
    public static EventPollDto ToDto(this EventPoll poll, string userId, bool isAdmin, DateTime utcNow)
    {
        var votes = poll.Options.SelectMany(o => o.Votes).ToList();
        return new EventPollDto
        {
            Id = poll.Id,
            Title = poll.Title,
            Description = poll.Description,
            CreatorId = poll.CreatorId,
            CreatorName = poll.Creator?.FullName ?? "Unknown",
            CreatorProfilePictureUrl = ProfilePicture(poll.Creator),
            CreatedOn = poll.CreatedOn,
            Deadline = poll.Deadline,
            RequiredRoles = poll.RequiredRoles.Select(r => r.Name ?? string.Empty).ToList(),
            IsClosed = poll.IsClosed,
            ClosedOn = poll.ClosedOn,
            VotingClosed = poll.IsVotingClosed(utcNow),
            ChosenOptionId = poll.ChosenOptionId,
            EventId = poll.EventId,
            CanManage = EventPollAccess.CanManage(poll, userId, isAdmin),
            HasAnswered = votes.Any(v => v.UserId == userId),
            RespondentCount = votes.Select(v => v.UserId).Distinct(StringComparer.Ordinal).Count(),
            Options = poll.Options
                .OrderBy(o => o.StartDateTime)
                .ThenBy(o => o.EndDateTime)
                .Select(o => o.ToDto(userId))
                .ToList()
        };
    }

    private static EventPollOptionDto ToDto(this EventPollOption option, string userId)
    {
        var yes = Users(option, EventPollAnswer.Yes);
        var maybe = Users(option, EventPollAnswer.Maybe);
        var no = Users(option, EventPollAnswer.No);
        return new EventPollOptionDto
        {
            Id = option.Id,
            StartDateTime = option.StartDateTime,
            EndDateTime = option.EndDateTime,
            YesCount = yes.Count,
            MaybeCount = maybe.Count,
            NoCount = no.Count,
            YesUsers = yes,
            MaybeUsers = maybe,
            NoUsers = no,
            UserAnswer = option.Votes.FirstOrDefault(v => v.UserId == userId)?.Answer
        };
    }

    private static List<EventResponseUserDto> Users(EventPollOption option, EventPollAnswer answer) =>
        option.Votes
            .Where(v => v.Answer == answer)
            .Select(v => new EventResponseUserDto
            {
                UserId = v.UserId,
                UserName = v.User?.FullName ?? "Unknown",
                ProfilePictureUrl = ProfilePicture(v.User)
            })
            .OrderBy(u => u.UserName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private static string? ProfilePicture(ApplicationUser? user) =>
        user?.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{user.ProfileImageId}" : null;
}
