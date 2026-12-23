using Mediator;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Birthdays;

/// <summary>Whose birthday it is on a day, with 29 February celebrated on the 28th in other years.</summary>
public static class BirthdayCalendar
{
    public static IReadOnlyCollection<(int Month, int Day)> CelebratedOn(DateOnly date)
    {
        var days = new List<(int, int)> { (date.Month, date.Day) };
        if (date is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(date.Year)) days.Add((2, 29));
        return days;
    }

    /// <summary>Today in the club's time zone.</summary>
    public static DateOnly Today(TimeProvider time) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, DutchTime.Zone));

    /// <summary>A day that exists in some year (29 February included).</summary>
    public static bool IsValid(int day, int month) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(2024, month);

    public static BirthdayMemberDto ToBirthdayDto(this ApplicationUser user) => new()
    {
        UserId = user.Id,
        Name = user.FullName,
        ProfilePictureUrl = user.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{user.ProfileImageId}" : null,
    };
}

internal sealed class GetBirthdayHandler(IApplicationUserRepository users) : IRequestHandler<GetBirthdayQuery, BirthdayDto>
{
    public async ValueTask<BirthdayDto> Handle(GetBirthdayQuery request, CancellationToken cancellationToken)
    {
        var user = await users.GetById(request.UserId);
        return new BirthdayDto { Day = user.BirthdayDay, Month = user.BirthdayMonth };
    }
}

internal sealed class SetBirthdayHandler(IApplicationUserRepository users) : IRequestHandler<SetBirthdayCommand, BirthdayDto>
{
    public async ValueTask<BirthdayDto> Handle(SetBirthdayCommand request, CancellationToken cancellationToken)
    {
        if (request.Day is null != request.Month is null)
            throw new ArgumentException("Vul zowel de dag als de maand in, of geen van beide.");
        if (request is { Day: { } day, Month: { } month } && !BirthdayCalendar.IsValid(day, month))
            throw new ArgumentException("Deze datum bestaat niet.");

        await users.SetBirthday(request.UserId, request.Month, request.Day);
        return new BirthdayDto { Day = request.Day, Month = request.Month };
    }
}

internal sealed class GetBirthdayGreetingsHandler(IApplicationUserRepository users, TimeProvider time)
    : IRequestHandler<GetBirthdayGreetingsQuery, IList<BirthdayGreetingDto>>
{
    public async ValueTask<IList<BirthdayGreetingDto>> Handle(GetBirthdayGreetingsQuery request, CancellationToken cancellationToken)
    {
        var members = await users.GetWithBirthday(BirthdayCalendar.CelebratedOn(BirthdayCalendar.Today(time)));
        return members
            .Select(u => new BirthdayGreetingDto { FirstName = string.IsNullOrWhiteSpace(u.Name) ? u.UserName ?? "" : u.Name.Trim() })
            .Where(g => g.FirstName.Length > 0)
            .ToList();
    }
}
