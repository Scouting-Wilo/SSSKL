using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Application.Features.Events.Commands.ResetCalendarFeed;
using SSSKL.Application.Features.Events.Queries.GetCalendarFeed;
using SSSKL.Application.Features.Events.Queries.GetEventCalendar;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class CalendarTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(Now));

    private static Event NewEvent(string title = "Kamp") => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        Description = "<p>Eerste regel</p><p>Tweede &amp; laatste</p>",
        StartDateTime = new DateTime(2026, 7, 1, 18, 0, 0, DateTimeKind.Utc),
        EndDateTime = new DateTime(2026, 7, 1, 22, 30, 0, DateTimeKind.Utc),
        LocationName = "Clubhuis, Wilo",
        Latitude = 52.1,
        Longitude = 5.2
    };

    [TestMethod]
    public void Write_SingleEvent_ProducesValidVEvent()
    {
        var e = NewEvent();

        var ics = IcsCalendar.Write([e], "https://ssskl.example", Now);

        ics.Should().StartWith("BEGIN:VCALENDAR\r\n").And.EndWith("END:VCALENDAR\r\n");
        ics.Should().Contain($"UID:{e.Id}@ssskl\r\n");
        ics.Should().Contain("DTSTART:20260701T180000Z\r\n");
        ics.Should().Contain("DTEND:20260701T223000Z\r\n");
        ics.Should().Contain("DTSTAMP:20260601T120000Z\r\n");
        ics.Should().Contain("SUMMARY:Kamp\r\n");
        ics.Should().Contain("LOCATION:Clubhuis\\, Wilo\r\n");
        ics.Should().Contain("GEO:52.1;5.2\r\n");
        ics.Should().Contain($"URL:https://ssskl.example/events/{e.Id}\r\n");
        ics.Should().NotContain("X-WR-CALNAME");
    }

    [TestMethod]
    public void Write_Feed_HasCalendarName()
    {
        var ics = IcsCalendar.Write([], null, Now, "SSSKL evenementen");

        ics.Should().Contain("X-WR-CALNAME:SSSKL evenementen\r\n");
        ics.Should().NotContain("BEGIN:VEVENT");
    }

    [TestMethod]
    public void Write_FoldsLongLinesAt75Octets()
    {
        var e = NewEvent(new string('é', 100));

        var ics = IcsCalendar.Write([e], null, Now);

        foreach (var line in ics.Split("\r\n"))
        {
            System.Text.Encoding.UTF8.GetByteCount(line).Should().BeLessThanOrEqualTo(75);
        }
        ics.Replace("\r\n ", string.Empty).Should().Contain("SUMMARY:" + new string('é', 100));
    }

    [TestMethod]
    public void HtmlToText_KeepsParagraphsAndDecodesEntities()
    {
        IcsCalendar.HtmlToText("<p>Eén</p><p>Twee &amp; <b>drie</b><br>vier</p>").Should().Be("Eén\nTwee & drie\nvier");
        IcsCalendar.HtmlToText(null).Should().BeEmpty();
    }

    [TestMethod]
    public void Escape_EscapesSpecialCharacters()
    {
        IcsCalendar.Escape("a;b,c\\d\r\ne").Should().Be("a\\;b\\,c\\\\d\\ne");
    }

    [TestMethod]
    public async Task GetEventCalendar_UnknownEvent_ThrowsNotFound()
    {
        var events = Substitute.For<IEventRepository>();
        var sut = new GetEventCalendarHandler(events, Substitute.For<IUserRoleProvider>(), _time);

        await sut.Invoking(s => s.Handle(new GetEventCalendarQuery(Guid.NewGuid(), null), CancellationToken.None).AsTask())
            .Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task GetEventCalendar_ReturnsTheEvent()
    {
        var e = NewEvent();
        var events = Substitute.For<IEventRepository>();
        events.GetById(e.Id).Returns(e);
        var sut = new GetEventCalendarHandler(events, Substitute.For<IUserRoleProvider>(), _time);

        var ics = await sut.Handle(new GetEventCalendarQuery(e.Id, "https://x"), CancellationToken.None);

        ics.Should().Contain($"UID:{e.Id}@ssskl");
    }

    [TestMethod]
    public async Task GetCalendarFeed_UnknownToken_ReturnsNull()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        var sut = new GetCalendarFeedHandler(users, Substitute.For<IEventRepository>(), Substitute.For<IUserRoleProvider>(), _time);

        (await sut.Handle(new GetCalendarFeedQuery("nope", null), CancellationToken.None)).Should().BeNull();
        (await sut.Handle(new GetCalendarFeedQuery(" ", null), CancellationToken.None)).Should().BeNull();
    }

    [TestMethod]
    public async Task GetCalendarFeed_LeavesOutDeclinedEvents()
    {
        var user = new ApplicationUser { Id = "u1" };
        var users = Substitute.For<IApplicationUserRepository>();
        users.FindByCalendarFeedToken("tok").Returns(user);
        var roles = Substitute.For<IUserRoleProvider>();
        roles.GetRoles("u1").Returns(new List<string> { Roles.User });
        var accepted = NewEvent("Ja");
        accepted.Responses = [new EventResponse { UserId = "u1", Status = EventResponseStatus.Accepted }];
        var declined = NewEvent("Nee");
        declined.Responses = [new EventResponse { UserId = "u1", Status = EventResponseStatus.Declined }];
        var open = NewEvent("Open");
        var events = Substitute.For<IEventRepository>();
        events.GetForCalendar(Now.AddDays(-GetCalendarFeedHandler.PastDays), Arg.Any<IList<string>?>(), false)
            .Returns(new List<Event> { accepted, declined, open });
        var sut = new GetCalendarFeedHandler(users, events, roles, _time);

        var ics = await sut.Handle(new GetCalendarFeedQuery("tok", null), CancellationToken.None);

        ics.Should().Contain("SUMMARY:Ja").And.Contain("SUMMARY:Open").And.NotContain("SUMMARY:Nee");
    }

    [TestMethod]
    public async Task GetCalendarFeed_AddsMembersBirthdaysAsYearlyAllDayEntries()
    {
        var user = new ApplicationUser { Id = "u1" };
        var users = Substitute.For<IApplicationUserRepository>();
        users.FindByCalendarFeedToken("tok").Returns(user);
        users.GetAllWithBirthday().Returns(new List<ApplicationUser>
        {
            new() { Id = "s", Name = "Sanne", Surname = "B", BirthdayMonth = 2, BirthdayDay = 29 }
        });
        var roles = Substitute.For<IUserRoleProvider>();
        roles.GetRoles("u1").Returns(new List<string> { Roles.User });
        var events = Substitute.For<IEventRepository>();
        events.GetForCalendar(default, default, default).ReturnsForAnyArgs(new List<Event>());
        var sut = new GetCalendarFeedHandler(users, events, roles, _time);

        var ics = await sut.Handle(new GetCalendarFeedQuery("tok", null), CancellationToken.None);

        ics.Should().Contain("UID:birthday-s@ssskl").And.Contain("DTSTART;VALUE=DATE:20000229")
            .And.Contain("DTEND;VALUE=DATE:20000301").And.Contain("RRULE:FREQ=YEARLY").And.Contain("SUMMARY:Sanne B jarig");
    }

    [TestMethod]
    public async Task GetCalendarFeedToken_ExistingToken_IsReturned()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        users.GetById("u1").Returns(new ApplicationUser { Id = "u1", CalendarFeedToken = "existing" });
        var sut = new GetCalendarFeedTokenHandler(users);

        var token = await sut.Handle(new GetCalendarFeedTokenCommand("u1"), CancellationToken.None);

        token.Should().Be("existing");
        await users.DidNotReceive().SetCalendarFeedToken(Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public async Task GetCalendarFeedToken_NoTokenOrReset_StoresANewOne()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        users.GetById("u1").Returns(new ApplicationUser { Id = "u1", CalendarFeedToken = "old" });
        var sut = new GetCalendarFeedTokenHandler(users);

        var token = await sut.Handle(new GetCalendarFeedTokenCommand("u1", Reset: true), CancellationToken.None);

        token.Should().NotBe("old").And.MatchRegex("^[A-Za-z0-9_-]{43}$");
        await users.Received(1).SetCalendarFeedToken("u1", token);
    }
}
