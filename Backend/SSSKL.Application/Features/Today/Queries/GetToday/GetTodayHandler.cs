using System.Globalization;
using Mediator;
using SSSKL.Application.Features.Birthdays;
using SSSKL.Application.Features.EventPolls;
using SSSKL.Application.Features.Events;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Today.Queries.GetToday;

internal sealed class GetTodayHandler(
    IEventRepository eventRepository,
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider,
    IApplicationUserRepository userRepository,
    TimeProvider timeProvider,
    IFeatureSwitches features) : IRequestHandler<GetTodayQuery, TodayDto>
{
    /// <summary>The most open polls shown; the strip links to the events page for the rest.</summary>
    internal const int MaxPolls = 3;

    /// <summary>How many polls are looked at to find the unanswered ones (open polls come first).</summary>
    private const int PollWindow = 50;

    public async ValueTask<TodayDto> Handle(GetTodayQuery request, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, DutchTime.Zone));
        var midnightLocal = today.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var midnightUtc = TimeZoneInfo.ConvertTimeToUtc(midnightLocal, DutchTime.Zone);

        var (roles, isAdmin) = await EventAccess.GetUserAccess(roleProvider, request.UserId);
        // Switched-off features stay out of the strip.
        var disabled = await features.GetDisabledAsync(cancellationToken);
        var events = disabled.Contains(AppFeatures.Events)
            ? []
            : await eventRepository.GetRunningBetween(nowUtc, midnightUtc, roles, isAdmin);

        var polls = disabled.Contains(AppFeatures.EventPolls)
            ? []
            : await pollRepository.GetAll(0, PollWindow, roles, isAdmin);
        var openPolls = polls
            .Select(p => p.ToDto(request.UserId, isAdmin, nowUtc))
            .Where(p => !p.VotingClosed && !p.HasAnswered)
            .OrderBy(p => p.Deadline ?? DateTime.MaxValue)
            .ThenByDescending(p => p.CreatedOn)
            .Take(MaxPolls)
            .ToList();

        var birthdays = await userRepository.GetWithBirthday(BirthdayCalendar.CelebratedOn(today));

        return new TodayDto
        {
            Birthdays = birthdays.Select(u => u.ToBirthdayDto()).ToList(),
            Date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Events = events.Select(e => e.ToDto(request.UserId)).ToList(),
            OpenPolls = openPolls
        };
    }
}
