using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SSSKL.Application.Features.Birthdays;
using SSSKL.Application.Features.Invites;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Invites;

[TestClass]
public class InviteAndBirthdayHandlerTests
{
    private static readonly DateTime Now = new(2027, 2, 28, 10, 0, 0, DateTimeKind.Utc);
    private IInviteLinkRepository _links = null!;
    private IApplicationUserRepository _users = null!;
    private IAuditLog _audit = null!;
    private FakeTimeProvider _time = null!;

    [TestInitialize]
    public void Init()
    {
        _links = Substitute.For<IInviteLinkRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _audit = Substitute.For<IAuditLog>();
        _time = new FakeTimeProvider(new DateTimeOffset(Now));
        _users.GetById("admin").Returns(new ApplicationUser { Id = "admin", Name = "Ricardo", Surname = "T" });
    }

    private static string Code => new('a', InviteLink.CodeLength);

    [TestMethod]
    public async Task Create_MakesAnUnguessableLinkThatExpiresAfterTheDays_AndAudits()
    {
        InviteLink? added = null;
        await _links.Add(Arg.Do<InviteLink>(l => added = l));
        var sut = new CreateInviteLinkHandler(_links, _users, _audit, _time);

        var dto = await sut.Handle(new CreateInviteLinkCommand("admin", 7, 20, "  Opkomst  "), CancellationToken.None);

        added.Should().NotBeNull();
        added!.Code.Should().HaveLength(InviteLink.CodeLength).And.MatchRegex("^[A-Za-z0-9_-]+$");
        added.ExpiresOn.Should().Be(Now.AddDays(7));
        added.Note.Should().Be("Opkomst");
        added.CreatedByName.Should().Be("Ricardo T");
        dto.IsActive.Should().BeTrue();
        dto.MaxUses.Should().Be(20);
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.UserInviteCreated), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [DataRow(0, null)]
    [DataRow(31, null)]
    [DataRow(7, 0)]
    [DataRow(7, 501)]
    public async Task Create_OutOfRange_IsRefused(int days, int? maxUses)
    {
        var sut = new CreateInviteLinkHandler(_links, _users, _audit, _time);

        var act = async () => await sut.Handle(new CreateInviteLinkCommand("admin", days, maxUses, null), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        await _links.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [TestMethod]
    public async Task Check_TellsWhetherTheLinkStillWorks()
    {
        _links.GetByCode(Code).Returns(new InviteLink { Code = Code, ExpiresOn = Now.AddDays(1) });
        var sut = new CheckInviteLinkHandler(_links, _time);

        (await sut.Handle(new CheckInviteLinkQuery(Code), CancellationToken.None)).Valid.Should().BeTrue();
        (await sut.Handle(new CheckInviteLinkQuery("short"), CancellationToken.None)).Valid.Should().BeFalse();

        _links.GetByCode(Code).Returns(new InviteLink { Code = Code, ExpiresOn = Now.AddDays(1), MaxUses = 2, UseCount = 2 });
        (await sut.Handle(new CheckInviteLinkQuery(Code), CancellationToken.None)).Valid.Should().BeFalse();

        _links.GetByCode(Code).Returns(new InviteLink { Code = Code, ExpiresOn = Now.AddDays(1), RevokedOn = Now });
        (await sut.Handle(new CheckInviteLinkQuery(Code), CancellationToken.None)).Valid.Should().BeFalse();
    }

    [TestMethod]
    public async Task Use_CountsAUseAndAudits_OnlyWhileTheLinkWorks()
    {
        _links.TryUse(Code, Now).Returns(true, false);
        _links.GetByCode(Code).Returns(new InviteLink { Code = Code, Note = "Opkomst" });
        var sut = new UseInviteLinkHandler(_links, _audit, _time);

        (await sut.Handle(new UseInviteLinkCommand(Code, "u1", "Nieuw Lid"), CancellationToken.None)).Should().BeTrue();
        (await sut.Handle(new UseInviteLinkCommand(Code, "u2", "Ander Lid"), CancellationToken.None)).Should().BeFalse();

        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r =>
            r.Action == AuditActions.UserJoinedByInvite && r.TargetUserId == "u1"), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Revoke_UnknownLink_IsNotFound()
    {
        var sut = new RevokeInviteLinkHandler(_links, _audit, _time);

        var act = async () => await sut.Handle(new RevokeInviteLinkCommand(Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public void CelebratedOn_ShowsLeapDayBirthdaysOnThe28thInOtherYears()
    {
        BirthdayCalendar.CelebratedOn(new DateOnly(2027, 2, 28)).Should().BeEquivalentTo(new[] { (2, 28), (2, 29) });
        BirthdayCalendar.CelebratedOn(new DateOnly(2028, 2, 28)).Should().BeEquivalentTo(new[] { (2, 28) });
        BirthdayCalendar.CelebratedOn(new DateOnly(2028, 2, 29)).Should().BeEquivalentTo(new[] { (2, 29) });
    }

    [TestMethod]
    [DataRow(29, 2, true)]
    [DataRow(31, 4, false)]
    [DataRow(0, 1, false)]
    [DataRow(1, 13, false)]
    public void IsValid_KnowsWhichDaysExist(int day, int month, bool valid) =>
        BirthdayCalendar.IsValid(day, month).Should().Be(valid);

    [TestMethod]
    public async Task SetBirthday_StoresOrClears_AndRefusesHalfOrImpossibleDates()
    {
        var sut = new SetBirthdayHandler(_users);

        await sut.Handle(new SetBirthdayCommand("u1", 12, 3), CancellationToken.None);
        await sut.Handle(new SetBirthdayCommand("u1", null, null), CancellationToken.None);
        var half = async () => await sut.Handle(new SetBirthdayCommand("u1", 12, null), CancellationToken.None);
        var impossible = async () => await sut.Handle(new SetBirthdayCommand("u1", 30, 2), CancellationToken.None);

        await half.Should().ThrowAsync<ArgumentException>();
        await impossible.Should().ThrowAsync<ArgumentException>();
        await _users.Received(1).SetBirthday("u1", 3, 12);
        await _users.Received(1).SetBirthday("u1", null, null);
    }

    [TestMethod]
    public async Task Greetings_GiveFirstNamesOfTodaysBirthdays()
    {
        _users.GetWithBirthday(Arg.Any<IReadOnlyCollection<(int, int)>>()).Returns(new List<ApplicationUser>
        {
            new() { Id = "s", Name = "Sanne", Surname = "Bakker" }
        });
        var sut = new GetBirthdayGreetingsHandler(_users, _time);

        var greetings = await sut.Handle(new GetBirthdayGreetingsQuery(), CancellationToken.None);

        greetings.Select(g => g.FirstName).Should().Equal("Sanne");
        await _users.Received(1).GetWithBirthday(Arg.Is<IReadOnlyCollection<(int Month, int Day)>>(d => d.Any(x => x.Month == 2 && x.Day == 29)));
    }
}
