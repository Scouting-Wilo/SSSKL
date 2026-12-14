using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class EventPollRepositoryTests : RepositoryTest
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private EventPollRepository _repository = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _options = GetOptions();
        _repository = new EventPollRepository(new MockDbContextFactory(_options));
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    private EventPoll NewPoll(string title = "Kerstdiner", DateTime? createdOn = null, params IdentityRole[] roles)
    {
        var poll = new EventPoll { Title = title, CreatorId = TestUser.Id, CreatedOn = createdOn ?? Now };
        poll.Options.Add(new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(5) });
        poll.Options.Add(new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(6), EndDateTime = Now.AddDays(6).AddHours(2) });
        foreach (var role in roles)
            poll.RequiredRoles.Add(role);
        return poll;
    }

    private async Task<IdentityRole> AddRole(string name)
    {
        await using var context = new ApplicationDbContext(_options);
        var role = new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() };
        context.Roles.Add(role);
        await context.SaveChangesAsync(TestContext.CancellationToken);
        return role;
    }

    [TestMethod]
    public async Task Add_ThenGetById_LoadsOptionsRolesAndCreator()
    {
        var role = await AddRole("Leiding");
        var poll = NewPoll(roles: role);

        await _repository.Add(poll);
        var loaded = await _repository.GetById(poll.Id);

        loaded.Should().NotBeNull();
        loaded!.Creator.Id.Should().Be(TestUser.Id);
        loaded.Options.Should().HaveCount(2);
        loaded.Options.Single(o => o.EndDateTime != null).EndDateTime!.Value.Kind.Should().Be(DateTimeKind.Utc);
        loaded.RequiredRoles.Select(r => r.Name).Should().Equal("Leiding");
    }

    [TestMethod]
    public async Task SetVote_AddsThenChangesTheAnswer()
    {
        var poll = NewPoll();
        await _repository.Add(poll);
        var option = poll.Options.First();

        await _repository.SetVote(option.Id, TestUser.Id, EventPollAnswer.Yes, Now);
        await _repository.SetVote(option.Id, TestUser.Id, EventPollAnswer.No, Now.AddMinutes(1));

        var loaded = await _repository.GetById(poll.Id);
        var vote = loaded!.Options.Single(o => o.Id == option.Id).Votes.Should().ContainSingle().Subject;
        vote.Answer.Should().Be(EventPollAnswer.No);
        vote.User.Should().NotBeNull();
    }

    [TestMethod]
    public async Task GetAll_FiltersByRole_AndListsOpenPollsFirst()
    {
        var role = await AddRole("Leiding");
        var closed = NewPoll("Gesloten", Now.AddDays(1));
        var open = NewPoll("Open", Now.AddDays(-1));
        var restricted = NewPoll("Leiding", Now, role);
        foreach (var p in new[] { closed, open, restricted })
            await _repository.Add(p);
        await _repository.Close(closed.Id, closed.Options.First().Id, Now);

        var member = await _repository.GetAll(0, 10, ["User"], false);
        var leader = await _repository.GetAll(0, 10, ["User", "Leiding"], false);
        var admin = await _repository.GetAll(0, 10, [], true);

        member.Select(p => p.Title).Should().Equal("Open", "Gesloten");
        (await _repository.GetCount(["User"], false)).Should().Be(2);
        leader.Select(p => p.Title).Should().Equal("Leiding", "Open", "Gesloten");
        admin.Should().HaveCount(3);
    }

    [TestMethod]
    public async Task Update_SyncsOptionsAndKeepsAnswersOfKeptOptions()
    {
        var poll = NewPoll();
        await _repository.Add(poll);
        var kept = poll.Options.First();
        var removed = poll.Options.Last();
        await _repository.SetVote(kept.Id, TestUser.Id, EventPollAnswer.Yes, Now);
        await _repository.SetVote(removed.Id, TestUser.Id, EventPollAnswer.Maybe, Now);

        var changed = await _repository.GetById(poll.Id);
        changed!.Title = "Nieuw";
        changed.Deadline = Now.AddDays(2);
        changed.Options = [changed.Options.Single(o => o.Id == kept.Id), new EventPollOption { PollId = poll.Id, StartDateTime = Now.AddDays(9) }];
        await _repository.Update(changed);

        var loaded = await _repository.GetById(poll.Id);
        loaded!.Title.Should().Be("Nieuw");
        loaded.Deadline.Should().Be(Now.AddDays(2));
        loaded.Options.Should().HaveCount(2);
        loaded.Options.Single(o => o.Id == kept.Id).Votes.Should().ContainSingle();
        loaded.Options.Should().NotContain(o => o.Id == removed.Id);
        await using var context = new ApplicationDbContext(_options);
        (await context.EventPollVote.CountAsync(TestContext.CancellationToken)).Should().Be(1);
    }

    [TestMethod]
    public async Task CloseAndLinkEvent_AreStored_AndDeletingTheEventUnlinks()
    {
        var poll = NewPoll();
        await _repository.Add(poll);
        var evt = new Event { Title = "Kerstdiner", Description = "x", CreatorId = TestUser.Id, StartDateTime = Now, EndDateTime = Now.AddHours(1) };
        await using (var context = new ApplicationDbContext(_options))
        {
            context.Event.Add(evt);
            await context.SaveChangesAsync(TestContext.CancellationToken);
        }

        await _repository.Close(poll.Id, poll.Options.Last().Id, Now);
        await _repository.LinkEvent(poll.Id, evt.Id);
        var loaded = await _repository.GetById(poll.Id);
        loaded!.IsClosed.Should().BeTrue();
        loaded.ChosenOptionId.Should().Be(poll.Options.Last().Id);
        loaded.EventId.Should().Be(evt.Id);

        await new EventRepository(new MockDbContextFactory(_options)).Delete(evt.Id);
        (await _repository.GetById(poll.Id))!.EventId.Should().BeNull();
    }

    [TestMethod]
    public async Task Delete_RemovesOptionsAndVotes()
    {
        var poll = NewPoll();
        await _repository.Add(poll);
        await _repository.SetVote(poll.Options.First().Id, TestUser.Id, EventPollAnswer.Yes, Now);

        await _repository.Delete(poll.Id);

        await using var context = new ApplicationDbContext(_options);
        (await context.EventPoll.CountAsync(TestContext.CancellationToken)).Should().Be(0);
        (await context.EventPollOption.CountAsync(TestContext.CancellationToken)).Should().Be(0);
        (await context.EventPollVote.CountAsync(TestContext.CancellationToken)).Should().Be(0);
    }

    [TestMethod]
    public async Task GetDueForReminder_OnlyOpenUnremindedPollsWithADeadlineInTheWindow()
    {
        var due = NewPoll("Due");
        due.Deadline = Now.AddHours(10);
        var later = NewPoll("Later");
        later.Deadline = Now.AddDays(3);
        var none = NewPoll("None");
        var reminded = NewPoll("Reminded");
        reminded.Deadline = Now.AddHours(5);
        var closed = NewPoll("Closed");
        closed.Deadline = Now.AddHours(5);
        foreach (var p in new[] { due, later, none, reminded, closed })
            await _repository.Add(p);
        await _repository.MarkReminderSent(reminded.Id, Now);
        await _repository.Close(closed.Id, closed.Options.First().Id, Now);

        var result = await _repository.GetDueForReminder(Now, Now.AddHours(24));

        result.Select(p => p.Title).Should().Equal("Due");
    }
}
