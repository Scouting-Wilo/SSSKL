using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Application.Features.TopUps.Commands.ChargeMembers;
using SSSKL.Application.Features.TopUps.Queries.PreviewMemberCharge;
using SSSKL.Application.Shared;
using SSSKL.Application.Validators.TopUps;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.TopUps;

[TestClass]
public class ChargeMembersHandlerTests
{
    private IApplicationUserRepository _users = null!;
    private IGlobalSettingRepository _settings = null!;
    private ITopUpRepository _topUps = null!;
    private IUserNotifier _notifier = null!;
    private IAuditLog _audit = null!;
    private readonly ApplicationUser _anna = new() { Id = "anna", UserName = "anna", Name = "Anna", Saldo = 30m };
    private readonly ApplicationUser _bram = new() { Id = "bram", UserName = "bram", Name = "Bram", Saldo = 5m };

    [TestInitialize]
    public void Setup()
    {
        _users = Substitute.For<IApplicationUserRepository>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _topUps = Substitute.For<ITopUpRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _audit = Substitute.For<IAuditLog>();
        _users.GetConsumerIds().Returns(["anna", "bram"]);
        _users.GetByIds(Arg.Any<IEnumerable<string>>())
            .Returns(ci => new[] { _anna, _bram }.Where(u => ci.Arg<IEnumerable<string>>().Contains(u.Id)).ToList());
        SetMinimum("0");
    }

    private void SetMinimum(string? value) =>
        _settings.GetByKey(GlobalSettingsKeys.MinimumSaldo)
            .Returns(value == null ? null : new GlobalSetting { Key = GlobalSettingsKeys.MinimumSaldo, Value = value });

    private ChargeMembersHandler Handler() =>
        new(new MemberChargeDtoValidator(), _users, _settings, _topUps, _notifier, _audit, NullLogger<ChargeMembersHandler>.Instance);

    private static MemberChargeDto Charge(bool allowBelow = false, params string[] ids) => new()
    {
        UserIds = ids.Length == 0 ? ["anna", "bram"] : ids,
        Amount = 10m,
        Description = "  Contributie 2027 ",
        AllowBelowMinimum = allowBelow
    };

    [TestMethod]
    public async Task Preview_ListsWhoGoesBelowTheMinimumFirst()
    {
        var sut = new PreviewMemberChargeHandler(new MemberChargeDtoValidator(), _users, _settings);

        var preview = await sut.Handle(new PreviewMemberChargeQuery(Charge()), CancellationToken.None);

        preview.MinimumSaldo.Should().Be(0m);
        preview.BelowMinimumCount.Should().Be(1);
        preview.Total.Should().Be(20m);
        preview.Members.Select(m => (m.UserId, m.NewSaldo, m.BelowMinimum))
            .Should().Equal(("bram", -5m, true), ("anna", 20m, false));
        await _topUps.DidNotReceiveWithAnyArgs().CreateRange(default!);
    }

    [TestMethod]
    public async Task Charge_BelowMinimumWithoutConfirmation_ThrowsConflictAndBooksNothing()
    {
        var act = () => Handler().Handle(new ChargeMembersCommand(Charge()), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>().WithMessage("1 lid komt onder het minimumsaldo*");
        await _topUps.DidNotReceiveWithAnyArgs().CreateRange(default!);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!);
    }

    [TestMethod]
    public async Task Charge_Confirmed_BooksNegativeTopUpsInOneCall_AuditsOnce_NotifiesEveryone()
    {
        IReadOnlyList<TopUp>? booked = null;
        await _topUps.CreateRange(Arg.Do<IReadOnlyList<TopUp>>(t => booked = t));

        var result = await Handler().Handle(new ChargeMembersCommand(Charge(allowBelow: true)), CancellationToken.None);

        result.Count.Should().Be(2);
        result.Total.Should().Be(20m);
        result.BelowMinimumCount.Should().Be(1);
        booked.Should().HaveCount(2);
        booked!.Should().OnlyContain(t => t.Saldo == -10m && t.Description == "Contributie 2027");
        await _audit.Received(1).RecordAsync(
            Arg.Is<AuditRecord>(r => r.Action == AuditActions.TopUpBulkCharged && r.Amount == -20m && r.TargetName == "Contributie 2027"),
            Arg.Any<CancellationToken>());
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.OrderBy(i => i).SequenceEqual(new[] { "anna", "bram" })),
            Arg.Any<string>(),
            "€ 10,00 in rekening gebracht: Contributie 2027",
            ChargeMembersHandler.SaldoLink,
            true,
            NotificationType.General);
    }

    [TestMethod]
    public async Task Charge_NoMinimumSetting_NeedsNoConfirmation()
    {
        SetMinimum(null);

        var result = await Handler().Handle(new ChargeMembersCommand(Charge()), CancellationToken.None);

        result.BelowMinimumCount.Should().Be(0);
        await _topUps.ReceivedWithAnyArgs(1).CreateRange(default!);
    }

    [TestMethod]
    public async Task Charge_IneligibleMember_ThrowsArgumentException()
    {
        // e.g. a kiosk, a pending guest, a reviewer or an archived account: not among the consumers
        var act = () => Handler().Handle(new ChargeMembersCommand(Charge(true, "anna", "kiosk")), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
        await _topUps.DidNotReceiveWithAnyArgs().CreateRange(default!);
    }

    [TestMethod]
    public async Task Charge_InvalidForm_ThrowsArgumentException()
    {
        var dto = Charge(true);
        dto.Amount = 0;

        var act = () => Handler().Handle(new ChargeMembersCommand(dto), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*groter dan 0*");
    }

    [TestMethod]
    public async Task Charge_NotificationFails_StillSucceeds()
    {
        _notifier.NotifyManyAsync(default, default!, default!, default, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("push down")));

        var result = await Handler().Handle(new ChargeMembersCommand(Charge(true)), CancellationToken.None);

        result.Count.Should().Be(2);
    }
}
