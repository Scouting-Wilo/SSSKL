using Mediator;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events.Queries.GetCalendarFeed;

internal sealed class GetCalendarFeedHandler(
    IApplicationUserRepository userRepository,
    IEventRepository eventRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<GetCalendarFeedQuery, string?>
{
    /// <summary>How long past events stay in the feed.</summary>
    public const int PastDays = 30;

    public async ValueTask<string?> Handle(GetCalendarFeedQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Token)) return null;

        var user = await userRepository.FindByCalendarFeedToken(request.Token);
        if (user == null) return null;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var (userRoles, isAdmin) = await EventAccess.GetUserAccess(roleProvider, user.Id);
        var events = await eventRepository.GetForCalendar(now.AddDays(-PastDays), userRoles, isAdmin);

        var visible = events.Where(e => !e.Responses.Any(r => r.UserId == user.Id && r.Status == EventResponseStatus.Declined));
        // Members also get the birthdays other members added, as yearly all-day entries.
        var birthdays = isAdmin || userRoles.Contains(Domain.Constants.Roles.User)
            ? await userRepository.GetAllWithBirthday()
            : [];
        return IcsCalendar.Write(visible, request.WebsiteUrl, now, "SSSKL evenementen", birthdays);
    }
}
