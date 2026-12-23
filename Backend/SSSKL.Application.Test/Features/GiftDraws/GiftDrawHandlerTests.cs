using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.GiftDraws;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.GiftDraws;

[TestClass]
public class GiftDrawHandlerTests
{
    private const string Organiser = "organiser";
    private IGiftDrawRepository _draws = null!;
    private IUserRoleProvider _roles = null!;
    private IApplicationUserRepository _users = null!;
    private IUserNotifier _notifier = null!;

    [TestInitialize]
    public void Setup()
    {
        _draws = Substitute.For<IGiftDrawRepository>();
        _roles = Substitute.For<IUserRoleProvider>();
        _roles.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _users = Substitute.For<IApplicationUserRepository>();
        _notifier = Substitute.For<IUserNotifier>();
    }

    private static GiftDrawWithParticipants Draw(Guid id, IEnumerable<string> participants, DateTime? drawnOn = null,
        IReadOnlyDictionary<string, string>? lots = null) =>
        new(new GiftDraw { Id = id, Name = "Sinterklaas", CreatedById = Organiser, DrawnOn = drawnOn },
            participants.Select(p => new GiftDrawParticipant
            {
                GiftDrawId = id,
                UserId = p,
                User = new ApplicationUser { Id = p, Name = p },
                Wishlist = $"wens van {p}",
                RecipientId = lots?.GetValueOrDefault(p),
            }).ToList());

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(10)]
    public void Assign_EveryoneGivesAndGetsOnce_NeverThemselves(int count)
    {
        var ids = Enumerable.Range(0, count).Select(i => $"u{i}").ToList();
        for (var run = 0; run < 50; run++)
        {
            var lots = GiftDrawAssigner.Assign(ids);
            lots.Keys.Should().BeEquivalentTo(ids);
            lots.Values.Should().BeEquivalentTo(ids);
            lots.Should().NotContain(p => p.Key == p.Value);
        }
    }

    [TestMethod]
    public void Assign_IsOneCircle()
    {
        var lots = GiftDrawAssigner.Assign(["a", "b", "c", "d", "e"]);
        var seen = new HashSet<string>();
        var current = "a";
        while (seen.Add(current)) current = lots[current];
        seen.Should().HaveCount(5);
    }

    [TestMethod]
    public void Assign_NeedsTwo() =>
        FluentActions.Invoking(() => GiftDrawAssigner.Assign(["a"])).Should().Throw<ArgumentException>();

    [TestMethod]
    public void ToDto_ShowsOnlyTheUsersOwnLotAndThatWishList()
    {
        var id = Guid.NewGuid();
        var item = Draw(id, ["a", "b", "c"], DateTime.UtcNow, new Dictionary<string, string> { ["a"] = "b", ["b"] = "c", ["c"] = "a" });

        var dto = item.ToDto("a", isAdmin: false);

        dto.Recipient!.Id.Should().Be("b");
        dto.Recipient.Wishlist.Should().Be("wens van b");
        dto.MyWishlist.Should().Be("wens van a");
        dto.Participants.Should().HaveCount(3).And.OnlyContain(p => p.Wishlist == null && p.HasWishlist);
        dto.CanManage.Should().BeFalse();
        item.ToDto("outsider", isAdmin: true).Should().Match<Contracts.Dto.Api.v1.GiftDrawDto>(d =>
            d.Recipient == null && d.MyWishlist == null && !d.IsParticipant && d.CanManage);
    }

    [TestMethod]
    public async Task Draw_StoresACompleteDrawAndNotifiesEveryParticipant()
    {
        var id = Guid.NewGuid();
        string[] participants = ["a", "b", "c", Organiser];
        _draws.GetById(id).Returns(Draw(id, participants));
        _users.GetConsumerIds().Returns(participants);
        _draws.SaveDraw(id, Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<DateTime>()).Returns(true);
        var now = new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 19, 0, 0, TimeSpan.Zero));

        await new DrawGiftDrawHandler(_draws, _roles, _users, _notifier, now).Handle(new DrawGiftDrawCommand(id, Organiser), CancellationToken.None);

        await _draws.Received(1).SaveDraw(id,
            Arg.Is<IReadOnlyDictionary<string, string>>(d => d.Count == 4 && d.All(p => p.Key != p.Value) && d.Values.Distinct().Count() == 4),
            now.GetUtcNow().UtcDateTime);
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.Order().SequenceEqual(participants.Order())),
            Arg.Any<string>(), Arg.Is<string>(m => m.Contains("Sinterklaas")), $"/lootjes/{id}", true, NotificationType.General);
    }

    [TestMethod]
    public async Task Draw_DropsArchivedMembers_ThenNeedsThree()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a", "b", "gone"]));
        _users.GetConsumerIds().Returns(["a", "b"]);

        var act = () => new DrawGiftDrawHandler(_draws, _roles, _users, _notifier, TimeProvider.System)
            .Handle(new DrawGiftDrawCommand(id, Organiser), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _draws.Received(1).RemoveParticipant(id, "gone");
        await _draws.DidNotReceiveWithAnyArgs().SaveDraw(default, default!, default);
    }

    [TestMethod]
    public async Task Draw_OnlyTheOrganiserOrAnAdmin()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a", "b", "c"]));

        var act = () => new DrawGiftDrawHandler(_draws, _roles, _users, _notifier, TimeProvider.System)
            .Handle(new DrawGiftDrawCommand(id, "a"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task Draw_ConflictWhenTheParticipantsChangedMeanwhile()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a", "b", "c"]));
        _users.GetConsumerIds().Returns(["a", "b", "c"]);
        _roles.GetRoles("admin").Returns([Roles.Admin]);
        _draws.SaveDraw(id, Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<DateTime>()).Returns(false);

        var act = () => new DrawGiftDrawHandler(_draws, _roles, _users, _notifier, TimeProvider.System)
            .Handle(new DrawGiftDrawCommand(id, "admin"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!);
    }

    [TestMethod]
    public async Task Reset_ForgetsTheLotsAndTellsTheParticipants()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a", "b", "c"], DateTime.UtcNow));

        await new ResetGiftDrawHandler(_draws, _roles, _notifier).Handle(new ResetGiftDrawCommand(id, Organiser), CancellationToken.None);

        await _draws.Received(1).ResetDraw(id);
        await _notifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>>(ids => ids.Count() == 3),
            Arg.Any<string>(), Arg.Any<string>(), $"/lootjes/{id}", true, NotificationType.General);
    }

    [TestMethod]
    public async Task Join_OthersOnlyByTheOrganiser_AndOnlyMembersWhoOrder()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a"]));
        _users.GetConsumerIds().Returns(["a", "b"]);
        var handler = new JoinGiftDrawHandler(_draws, _roles, _users);

        await FluentActions.Awaiting(() => handler.Handle(new JoinGiftDrawCommand(id, "a", "b"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await FluentActions.Awaiting(() => handler.Handle(new JoinGiftDrawCommand(id, Organiser, "kiosk"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();

        await handler.Handle(new JoinGiftDrawCommand(id, "b", "b"), CancellationToken.None);
        await handler.Handle(new JoinGiftDrawCommand(id, Organiser, "b"), CancellationToken.None);
        await _draws.Received(2).AddParticipant(id, "b");
    }

    [TestMethod]
    public async Task Wishlist_OnlyForParticipants_AndLimited()
    {
        var id = Guid.NewGuid();
        _draws.GetById(id).Returns(Draw(id, ["a"]));
        var handler = new SetGiftDrawWishlistHandler(_draws, _roles);

        await FluentActions.Awaiting(() => handler.Handle(new SetGiftDrawWishlistCommand(id, "b", "boek"), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => handler.Handle(new SetGiftDrawWishlistCommand(id, "a", new string('x', 501)), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();

        await handler.Handle(new SetGiftDrawWishlistCommand(id, "a", "   "), CancellationToken.None);
        await _draws.Received(1).SetWishlist(id, "a", null);
    }

    [TestMethod]
    [DataRow("", null)]
    [DataRow("Kerst", 0.0)]
    [DataRow("Kerst", 1000.01)]
    [DataRow("Kerst", 10.005)]
    public void Validate_RejectsBadInput(string name, double? budget) =>
        FluentActions.Invoking(() => GiftDrawAccess.Validate(name, null, (decimal?)budget)).Should().Throw<ArgumentException>();

    [TestMethod]
    public void Validate_Trims() =>
        GiftDrawAccess.Validate("  Kerst ", "  ", 12.5m).Should().Be(("Kerst", (string?)null, (decimal?)12.5m));
}
