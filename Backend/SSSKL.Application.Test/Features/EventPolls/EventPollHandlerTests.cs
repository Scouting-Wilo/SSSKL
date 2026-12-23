using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SSSKL.Application.Features.EventPolls.Commands.AnswerEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.CloseEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.CreateEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.DeleteEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.UpdateEventPoll;
using SSSKL.Application.Features.EventPolls.Queries.GetEventPollById;
using SSSKL.Application.Features.EventPolls.Queries.GetEventPolls;
using SSSKL.Application.Features.Events.Commands.CreateEvent;
using SSSKL.Application.Features.Notifications.Commands.SendScheduledNotifications;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Application.Test.Util;

namespace SSSKL.Application.Test.Features.EventPolls;

[TestClass]
public class EventPollHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private IEventPollRepository _polls = null!;
    private IRoleRepository _roles = null!;
    private IApplicationUserRepository _users = null!;
    private IUserRoleProvider _roleProvider = null!;
    private IUserNotifier _notifier = null!;
    private FakeTimeProvider _time = null!;
    private readonly Dictionary<Guid, EventPoll> _stored = new();

    [TestInitialize]
    public void Init()
    {
        _polls = Substitute.For<IEventPollRepository>();
        _roles = Substitute.For<IRoleRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _roleProvider = Substitute.For<IUserRoleProvider>();
        _notifier = Substitute.For<IUserNotifier>();
        _time = new FakeTimeProvider(new DateTimeOffset(Now));

        _roleProvider.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _roleProvider.GetRoles("admin").Returns([Roles.Admin]);
        _roles.GetByNames(Arg.Any<IEnumerable<string>>())
            .Returns(ci => ci.Arg<IEnumerable<string>>().Select(n => new IdentityRole(n)).ToList());
        _polls.When(p => p.Add(Arg.Any<EventPoll>())).Do(ci => Store(ci.Arg<EventPoll>()));
        _polls.GetById(Arg.Any<Guid>()).Returns(ci => _stored.GetValueOrDefault(ci.Arg<Guid>()));
    }

    private EventPoll Store(EventPoll poll)
    {
        _stored[poll.Id] = poll;
        return poll;
    }

    private EventPoll Poll(string creator = "creator", params string[] roles)
    {
        var poll = new EventPoll { Title = "Kerstdiner", CreatorId = creator };
        poll.Options.Add(new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(10) });
        poll.Options.Add(new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(3) });
        foreach (var role in roles)
            poll.RequiredRoles.Add(new IdentityRole(role));
        return Store(poll);
    }

    private static EventPollCreateDto CreateDto(params string[] roles) => new()
    {
        Title = "  Kerstdiner ",
        Description = "Waar en wanneer?",
        Deadline = Now.AddDays(2),
        RequiredRoles = roles,
        Options =
        [
            new EventPollOptionCreateDto { StartDateTime = Now.AddDays(10) },
            new EventPollOptionCreateDto { StartDateTime = Now.AddDays(11), EndDateTime = Now.AddDays(11).AddHours(3) }
        ]
    };

    private CreateEventPollHandler CreateHandler() =>
        new(_polls, _roles, _users, _roleProvider, _notifier, _time, NullLogger<CreateEventPollHandler>.Instance);

    [TestMethod]
    public async Task Create_StoresThePoll_AndNotifiesMembersButNotTheCreator()
    {
        _users.GetConsumerIds().Returns(["creator", "a", "b"]);

        var dto = await CreateHandler().Handle(new CreateEventPollCommand(CreateDto(), "creator"), CancellationToken.None);

        dto.Title.Should().Be("Kerstdiner");
        dto.Options.Should().HaveCount(2);
        dto.CanManage.Should().BeTrue();
        dto.IsClosed.Should().BeFalse();
        dto.Deadline.Should().Be(Now.AddDays(2));
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>?>(ids => ids!.OrderBy(i => i).SequenceEqual(new[] { "a", "b" })),
            "Nieuwe datumpeiling: Kerstdiner", Arg.Any<string>(), $"/events/polls/{dto.Id}", true, NotificationType.EventPolls);
    }

    [TestMethod]
    public async Task Create_WithRoles_NotifiesOnlyThatRole_AndDropsProtectedRoles()
    {
        _roles.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(["leiding"]);

        var dto = await CreateHandler().Handle(new CreateEventPollCommand(CreateDto("Leiding", Roles.User), "creator"), CancellationToken.None);

        dto.RequiredRoles.Should().Equal("Leiding");
        await _users.DidNotReceive().GetConsumerIds();
        await _notifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>?>(ids => ids!.Single() == "leiding"),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), true, NotificationType.EventPolls);
    }

    [TestMethod]
    public async Task Create_NotificationFailure_StillReturnsThePoll()
    {
        _users.GetConsumerIds().Returns(["a"]);
        _notifier.NotifyManyAsync(default, default!, default!).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("push")));

        var dto = await CreateHandler().Handle(new CreateEventPollCommand(CreateDto(), "creator"), CancellationToken.None);

        dto.Title.Should().Be("Kerstdiner");
    }

    [TestMethod]
    public async Task GetById_HidesPollsOfOtherRoles_ButAdminsSeeThem()
    {
        var poll = Poll("creator", "Leiding");
        var handler = new GetEventPollByIdHandler(_polls, _roleProvider, _time);

        await handler.Invoking(h => h.Handle(new GetEventPollByIdQuery(poll.Id, "member"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<NotFoundException>();
        (await handler.Handle(new GetEventPollByIdQuery(poll.Id, "admin"), CancellationToken.None)).CanManage.Should().BeTrue();
    }

    [TestMethod]
    public async Task GetById_MapsCountsUsersAndTheViewersAnswer_OptionsByStart()
    {
        var poll = Poll();
        var later = poll.Options.First();
        later.Votes.Add(new EventPollVote { OptionId = later.Id, UserId = "member", Answer = EventPollAnswer.Yes, User = new ApplicationUser { Name = "Bert" } });
        later.Votes.Add(new EventPollVote { OptionId = later.Id, UserId = "other", Answer = EventPollAnswer.Maybe });
        poll.Options.Last().Votes.Add(new EventPollVote { UserId = "other", Answer = EventPollAnswer.No });

        var dto = await new GetEventPollByIdHandler(_polls, _roleProvider, _time)
            .Handle(new GetEventPollByIdQuery(poll.Id, "member"), CancellationToken.None);

        dto.CanManage.Should().BeFalse();
        dto.HasAnswered.Should().BeTrue();
        dto.RespondentCount.Should().Be(2);
        dto.Options.Select(o => o.StartDateTime).Should().BeInAscendingOrder();
        var option = dto.Options.Single(o => o.Id == later.Id);
        (option.YesCount, option.MaybeCount, option.NoCount).Should().Be((1, 1, 0));
        option.UserAnswer.Should().Be(EventPollAnswer.Yes);
        option.YesUsers.Single().UserId.Should().Be("member");
        dto.Options.Single(o => o.Id != later.Id).UserAnswer.Should().BeNull();
    }

    [TestMethod]
    public async Task GetAll_PassesTheViewersRoles()
    {
        _roleProvider.GetRoles("member").Returns([Roles.User, "Leiding"]);
        _polls.GetAll(0, 15, Arg.Any<IList<string>>(), false).Returns([Poll()]);
        _polls.GetCount(Arg.Any<IList<string>>(), false).Returns(1);

        var page = await new GetEventPollsHandler(_polls, _roleProvider, _time)
            .Handle(new GetEventPollsQuery("member"), CancellationToken.None);

        page.TotalCount.Should().Be(1);
        page.Items.Should().ContainSingle();
        await _polls.Received(1).GetAll(0, 15, Arg.Is<IList<string>>(r => r.Contains("Leiding")), false);
    }

    [TestMethod]
    public async Task Answer_StoresTheAnswer()
    {
        var poll = Poll();
        var option = poll.Options.First();

        await new AnswerEventPollHandler(_polls, _roleProvider, _time)
            .Handle(new AnswerEventPollCommand(poll.Id, option.Id, "member", EventPollAnswer.Maybe), CancellationToken.None);

        await _polls.Received(1).SetVote(option.Id, "member", EventPollAnswer.Maybe, Now);
    }

    [TestMethod]
    public async Task Answer_AfterDeadlineOrClose_Returns409()
    {
        var late = Poll();
        late.Deadline = Now.AddMinutes(-1);
        var closed = Poll();
        closed.ClosedOn = Now.AddDays(-1);
        var handler = new AnswerEventPollHandler(_polls, _roleProvider, _time);

        await handler.Invoking(h => h.Handle(new AnswerEventPollCommand(late.Id, late.Options.First().Id, "member", EventPollAnswer.Yes), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await handler.Invoking(h => h.Handle(new AnswerEventPollCommand(closed.Id, closed.Options.First().Id, "member", EventPollAnswer.Yes), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await _polls.DidNotReceiveWithAnyArgs().SetVote(default, default!, default, default);
    }

    [TestMethod]
    public async Task Answer_UnknownOptionOrInvisiblePoll_IsNotFound()
    {
        var poll = Poll();
        var hidden = Poll("creator", "Leiding");
        var handler = new AnswerEventPollHandler(_polls, _roleProvider, _time);

        await handler.Invoking(h => h.Handle(new AnswerEventPollCommand(poll.Id, Guid.NewGuid(), "member", EventPollAnswer.Yes), CancellationToken.None).AsTask())
            .Should().ThrowAsync<NotFoundException>();
        await handler.Invoking(h => h.Handle(new AnswerEventPollCommand(hidden.Id, hidden.Options.First().Id, "member", EventPollAnswer.Yes), CancellationToken.None).AsTask())
            .Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task Close_ByTheCreator_StoresThePick()
    {
        var poll = Poll();
        var option = poll.Options.Last();

        await new CloseEventPollHandler(_polls, _roleProvider, _time)
            .Handle(new CloseEventPollCommand(poll.Id, option.Id, "creator"), CancellationToken.None);

        await _polls.Received(1).Close(poll.Id, option.Id, Now);
    }

    [TestMethod]
    public async Task Close_ByAnotherMember_Is403_ByAnAdminWorks()
    {
        var poll = Poll();
        var handler = new CloseEventPollHandler(_polls, _roleProvider, _time);

        await handler.Invoking(h => h.Handle(new CloseEventPollCommand(poll.Id, poll.Options.First().Id, "member"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await handler.Handle(new CloseEventPollCommand(poll.Id, poll.Options.First().Id, "admin"), CancellationToken.None);
        await _polls.Received(1).Close(poll.Id, poll.Options.First().Id, Now);
    }

    [TestMethod]
    public async Task Close_OptionOfAnotherPoll_Is400_AlreadyClosed_Is409()
    {
        var poll = Poll();
        var closed = Poll();
        closed.ClosedOn = Now;
        var handler = new CloseEventPollHandler(_polls, _roleProvider, _time);

        await handler.Invoking(h => h.Handle(new CloseEventPollCommand(poll.Id, Guid.NewGuid(), "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
        await handler.Invoking(h => h.Handle(new CloseEventPollCommand(closed.Id, closed.Options.First().Id, "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task Update_KeepsKnownOptions_AddsNewOnes_AndResetsTheReminderForANewDeadline()
    {
        var poll = Poll();
        poll.Deadline = Now.AddDays(1);
        poll.ReminderSentOn = Now;
        var kept = poll.Options.First();
        EventPoll? saved = null;
        await _polls.Update(Arg.Do<EventPoll>(p => saved = p));
        var dto = CreateDto();
        dto.Options = [new EventPollOptionCreateDto { Id = kept.Id, StartDateTime = kept.StartDateTime }, new EventPollOptionCreateDto { StartDateTime = Now.AddDays(20) }];

        await new UpdateEventPollHandler(_polls, _roles, _roleProvider, _time)
            .Handle(new UpdateEventPollCommand(poll.Id, dto, "creator"), CancellationToken.None);

        saved.Should().NotBeNull();
        saved!.Options.Should().HaveCount(2).And.Contain(kept);
        saved.ReminderSentOn.Should().BeNull();
        saved.Title.Should().Be("Kerstdiner");
    }

    [TestMethod]
    public async Task Update_UnknownOptionId_Is400_ClosedPoll_Is409_OtherMember_Is403()
    {
        var poll = Poll();
        var closed = Poll();
        closed.ClosedOn = Now;
        var handler = new UpdateEventPollHandler(_polls, _roles, _roleProvider, _time);
        var unknown = CreateDto();
        unknown.Options[0].Id = Guid.NewGuid();

        await handler.Invoking(h => h.Handle(new UpdateEventPollCommand(poll.Id, unknown, "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
        await handler.Invoking(h => h.Handle(new UpdateEventPollCommand(closed.Id, CreateDto(), "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await handler.Invoking(h => h.Handle(new UpdateEventPollCommand(poll.Id, CreateDto(), "member"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task Delete_OnlyCreatorOrAdmin()
    {
        var poll = Poll();
        var handler = new DeleteEventPollHandler(_polls, _roleProvider);

        await handler.Invoking(h => h.Handle(new DeleteEventPollCommand(poll.Id, "member"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await handler.Handle(new DeleteEventPollCommand(poll.Id, "admin"), CancellationToken.None);
        await _polls.Received(1).Delete(poll.Id);
    }

    private CreateEventHandler CreateEventHandler(IEventRepository events) =>
        new(events, _roles, _users, Substitute.For<IBlobStorageAgent>(), Substitute.For<IEventNotifier>(), _polls, _roleProvider,
            Substitute.For<IUserNotifier>(), TimeProvider.System, NullLogger<CreateEventHandler>.Instance);

    private static EventCreateDto EventDto(Guid pollId) => new()
    {
        Title = "Kerstdiner",
        Description = "<p>Eten</p>",
        StartDateTime = Now.AddDays(10),
        EndDateTime = Now.AddDays(10).AddHours(3),
        PollId = pollId
    };

    [TestMethod]
    public async Task CreateEvent_FromAClosedPoll_LinksThePoll()
    {
        var poll = Poll();
        poll.ClosedOn = Now;
        var events = Substitute.For<IEventRepository>();
        Event? added = null;
        await events.Add(Arg.Do<Event>(e => added = e));
        events.GetById(Arg.Any<Guid>()).Returns(_ => added);

        await CreateEventHandler(events).Handle(new CreateEventCommand(EventDto(poll.Id), "creator"), CancellationToken.None);

        await _polls.Received(1).LinkEvent(poll.Id, added!.Id);
    }

    [TestMethod]
    public async Task CreateEvent_FromAnOpenLinkedOrForeignPoll_CreatesNothing()
    {
        var open = Poll();
        var linked = Poll();
        linked.ClosedOn = Now;
        linked.EventId = Guid.NewGuid();
        var foreign = Poll("someone-else");
        foreign.ClosedOn = Now;
        var events = Substitute.For<IEventRepository>();
        var handler = CreateEventHandler(events);

        await handler.Invoking(h => h.Handle(new CreateEventCommand(EventDto(open.Id), "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await handler.Invoking(h => h.Handle(new CreateEventCommand(EventDto(linked.Id), "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await handler.Invoking(h => h.Handle(new CreateEventCommand(EventDto(foreign.Id), "creator"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await events.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [TestMethod]
    public async Task Scheduled_PollReminder_GoesToInvitedMembersWhoHaventAnswered()
    {
        var poll = Poll();
        poll.Deadline = Now.AddHours(20);
        poll.Options.First().Votes.Add(new EventPollVote { UserId = "answered", Answer = EventPollAnswer.No });
        _polls.GetDueForReminder(Now, Now.AddHours(24)).Returns([poll]);
        _users.GetConsumerIds().Returns(["answered", "quiet"]);
        var sut = new SendScheduledNotificationsHandler(Substitute.For<IEventRepository>(), _users, _roles, _notifier,
            Substitute.For<IPushWarnings>(), _polls, new TestFeatureSwitches(), Substitute.For<ISaldoHistoryRepository>(), Substitute.For<IGlobalSettingRepository>(), NullLogger<SendScheduledNotificationsHandler>.Instance);

        await sut.Handle(new SendScheduledNotificationsCommand(Now), CancellationToken.None);

        await _polls.Received(1).MarkReminderSent(poll.Id, Now);
        await _notifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>?>(ids => ids!.Single() == "quiet"),
            "Herinnering: Kerstdiner", Arg.Is<string>(m => m.Contains("morgen om")), $"/events/polls/{poll.Id}", true, NotificationType.EventPolls);
    }
}
