using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SSSKL.Application.Features.Today.Queries.GetToday;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Application.Test.Util;

namespace SSSKL.Application.Test.Features.Today;

[TestClass]
public class GetTodayHandlerTests
{
    // 18 December 2026, 22:30 UTC = 23:30 in Amsterdam (UTC+1): midnight is half an hour away.
    private static readonly DateTime Now = new(2026, 12, 18, 22, 30, 0, DateTimeKind.Utc);

    private IEventRepository _events = null!;
    private IEventPollRepository _polls = null!;
    private IUserRoleProvider _roles = null!;
    private IApplicationUserRepository _users = null!;
    private FakeTimeProvider _time = null!;

    [TestInitialize]
    public void Init()
    {
        _events = Substitute.For<IEventRepository>();
        _polls = Substitute.For<IEventPollRepository>();
        _roles = Substitute.For<IUserRoleProvider>();
        _users = Substitute.For<IApplicationUserRepository>();
        _users.GetWithBirthday(default!).ReturnsForAnyArgs(new List<ApplicationUser>());
        _time = new FakeTimeProvider(new DateTimeOffset(Now));
        _roles.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _events.GetRunningBetween(default, default, default, default).ReturnsForAnyArgs(new List<Event>());
        _polls.GetAll(default, default, default, default).ReturnsForAnyArgs(new List<EventPoll>());
    }

    private readonly TestFeatureSwitches _features = new();

    private GetTodayHandler Handler() => new(_events, _polls, _roles, _users, _time, _features);

    private static EventPoll Poll(string title, DateTime? deadline, string? answeredBy = null, bool closed = false)
    {
        var poll = new EventPoll { Title = title, CreatorId = "creator", Deadline = deadline, ClosedOn = closed ? Now : null };
        var option = new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(5) };
        if (answeredBy != null)
            option.Votes.Add(new EventPollVote { OptionId = option.Id, UserId = answeredBy, Answer = EventPollAnswer.Yes });
        poll.Options.Add(option);
        return poll;
    }

    [TestMethod]
    public async Task Handle_AsksForEventsUntilMidnightInAmsterdam()
    {
        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.Date.Should().Be("2026-12-18");
        await _events.Received(1).GetRunningBetween(
            Now,
            new DateTime(2026, 12, 18, 23, 0, 0, DateTimeKind.Utc),
            Arg.Is<IList<string>>(r => r.Contains(Roles.User)),
            false);
    }

    [TestMethod]
    public async Task Handle_ListsTodaysBirthdaysInAmsterdam()
    {
        var sanne = new ApplicationUser { Id = "sanne", Name = "Sanne", Surname = "B", ProfileImageId = Guid.NewGuid() };
        _users.GetWithBirthday(Arg.Is<IReadOnlyCollection<(int Month, int Day)>>(d => d.Count == 1 && d.First().Month == 12 && d.First().Day == 18))
            .Returns(new List<ApplicationUser> { sanne });

        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.Birthdays.Should().ContainSingle().Which.Should().BeEquivalentTo(new BirthdayMemberDto
        {
            UserId = "sanne", Name = "Sanne B", ProfilePictureUrl = $"/api/v1/blob/profilepicture/image/{sanne.ProfileImageId}"
        });
    }

    [TestMethod]
    public async Task Handle_AfterMidnightUtcStillUsesTheDutchDay()
    {
        // 23:30 UTC on the 18th is already the 19th in Amsterdam.
        _time.SetUtcNow(new DateTimeOffset(Now.AddHours(1)));

        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.Date.Should().Be("2026-12-19");
        await _events.Received(1).GetRunningBetween(
            Arg.Any<DateTime>(), new DateTime(2026, 12, 19, 23, 0, 0, DateTimeKind.Utc), Arg.Any<IList<string>?>(), false);
    }

    [TestMethod]
    public async Task Handle_MapsTheEventsWithTheUsersResponse()
    {
        var e = new Event { Title = "Kerstborrel", CreatorId = "creator", StartDateTime = Now.AddMinutes(-60), EndDateTime = Now.AddHours(2) };
        e.Responses.Add(new EventResponse { EventId = e.Id, UserId = "me", Status = EventResponseStatus.Accepted });
        _events.GetRunningBetween(default, default, default, default).ReturnsForAnyArgs(new List<Event> { e });

        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.Events.Should().ContainSingle();
        result.Events[0].Title.Should().Be("Kerstborrel");
        result.Events[0].UserResponse.Should().Be(EventResponseStatus.Accepted);
    }

    [TestMethod]
    public async Task Handle_ListsOnlyOpenUnansweredPolls_SoonestDeadlineFirst_AtMostThree()
    {
        _polls.GetAll(default, default, default, default).ReturnsForAnyArgs(new List<EventPoll>
        {
            Poll("Geen deadline", null),
            Poll("Beantwoord", Now.AddDays(1), answeredBy: "me"),
            Poll("Gesloten", Now.AddDays(1), closed: true),
            Poll("Verlopen", Now.AddDays(-1)),
            Poll("Later", Now.AddDays(4)),
            Poll("Morgen", Now.AddDays(1)),
            Poll("Overmorgen", Now.AddDays(2))
        });

        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.OpenPolls.Select(p => p.Title).Should().Equal("Morgen", "Overmorgen", "Later");
    }

    [TestMethod]
    public async Task Handle_PassesAdminAccessOn()
    {
        _roles.GetRoles("admin").Returns([Roles.Admin]);

        await Handler().Handle(new GetTodayQuery("admin"), CancellationToken.None);

        await _events.Received(1).GetRunningBetween(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<IList<string>?>(), true);
        await _polls.Received(1).GetAll(Arg.Is(0), Arg.Any<int>(), Arg.Any<IList<string>?>(), true);
    }

    [TestMethod]
    public async Task Handle_SwitchedOffEventsAndPolls_StayOutOfTheStrip()
    {
        _features.Disabled.UnionWith([AppFeatures.Events, AppFeatures.EventPolls]);

        var result = await Handler().Handle(new GetTodayQuery("me"), CancellationToken.None);

        result.Events.Should().BeEmpty();
        result.OpenPolls.Should().BeEmpty();
        await _events.DidNotReceiveWithAnyArgs().GetRunningBetween(default, default, default, default);
        await _polls.DidNotReceiveWithAnyArgs().GetAll(default, default, default, default);
    }
}
