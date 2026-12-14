using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.ReturnsExtensions;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Shared;

[TestClass]
public class AdminAlertsTests
{
    private IRoleRepository _roles = null!;
    private IApplicationUserRepository _users = null!;
    private IGlobalSettingRepository _settings = null!;
    private IUserNotifier _notifier = null!;
    private IAdminAlertSender _email = null!;
    private ICurrentActor _actor = null!;
    private AdminAlerts _sut = null!;

    private static readonly ApplicationUser AdminA = new() { Id = "admin-a", UserName = "alice", Email = "alice@example.com" };
    private static readonly ApplicationUser AdminB = new() { Id = "admin-b", UserName = "bob", Email = "bob@example.com" };
    private static readonly ApplicationUser AdminWithoutEmail = new() { Id = "admin-c", UserName = "carol", Email = null };

    [TestInitialize]
    public void Init()
    {
        _roles = Substitute.For<IRoleRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _email = Substitute.For<IAdminAlertSender>();
        _actor = Substitute.For<ICurrentActor>();
        _actor.UserId.Returns(AdminA.Id);
        _actor.UserName.Returns(AdminA.UserName);

        IList<string> adminIds = [AdminA.Id, AdminB.Id, AdminWithoutEmail.Id];
        _roles.GetUserIdsInRoles(Arg.Is<IEnumerable<string>>(r => r.Single() == Roles.Admin)).Returns(adminIds);
        _users.GetByIds(adminIds).Returns([AdminA, AdminB, AdminWithoutEmail]);

        _sut = new AdminAlerts(_roles, _users, _settings, _notifier, _email, _actor, NullLogger<AdminAlerts>.Instance);
    }

    private void Threshold(string value) =>
        _settings.GetByKey(GlobalSettingsKeys.LargeTopUpAlertThreshold)
            .Returns(new GlobalSetting { Key = GlobalSettingsKeys.LargeTopUpAlertThreshold, Value = value });

    private async Task ShouldHaveAlerted(string title, string message)
    {
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { AdminA.Id, AdminB.Id, AdminWithoutEmail.Id })),
            title, message, AdminAlerts.Link, true, NotificationType.AdminAlerts);
        await _email.Received(1).SendAdminAlertAsync(AdminA.Email!, title, message);
        await _email.Received(1).SendAdminAlertAsync(AdminB.Email!, title, message);
        await _email.Received(2).SendAdminAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    private async Task ShouldNotHaveAlerted()
    {
        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!, default, default, default);
        await _email.DidNotReceiveWithAnyArgs().SendAdminAlertAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task AdminRoleGranted_AlertsEveryAdmin_IncludingTheActor_NamingActorAndTarget()
    {
        await _sut.AdminRoleGrantedAsync("u1", "dave");

        await ShouldHaveAlerted("Nieuwe beheerder", "alice heeft dave beheerder gemaakt.");
    }

    [TestMethod]
    public async Task TopUp_AboveTheDefaultThreshold_Alerts()
    {
        await _sut.TopUpBookedAsync("u1", "dave", 150m);

        await ShouldHaveAlerted("Grote opwaardering", "alice heeft het saldo van dave met € 150,00 opgewaardeerd.");
    }

    [TestMethod]
    [DataRow("100")]
    [DataRow("99,99")]
    public async Task TopUp_AtOrBelowTheDefaultThreshold_DoesNotAlert(string amount)
    {
        await _sut.TopUpBookedAsync("u1", "dave", decimal.Parse(amount.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture));

        await ShouldNotHaveAlerted();
    }

    [TestMethod]
    public async Task TopUp_UsesTheConfiguredThreshold()
    {
        Threshold("25,50");

        await _sut.TopUpBookedAsync("u1", "dave", 25.50m);
        await ShouldNotHaveAlerted();

        await _sut.TopUpBookedAsync("u1", "dave", 26m);
        await _notifier.Received(1).NotifyManyAsync(Arg.Any<IEnumerable<string>>(), "Grote opwaardering", Arg.Any<string>(),
            AdminAlerts.Link, true, NotificationType.AdminAlerts);
    }

    [TestMethod]
    public async Task SaldoTransfer_AboveTheThreshold_Alerts_AtOrBelowDoesNot()
    {
        await _sut.SaldoTransferredAsync("Anna S", "Bram", 100m);
        await ShouldNotHaveAlerted();

        await _sut.SaldoTransferredAsync("Anna S", "Bram", 150m);
        await ShouldHaveAlerted("Grote overboeking", "Anna S heeft € 150,00 saldo naar Bram gestuurd.");
    }

    [TestMethod]
    public async Task TopUp_LargeNegativeCorrection_AlsoAlerts()
    {
        await _sut.TopUpBookedAsync("u1", "dave", -150m);

        await ShouldHaveAlerted("Grote opwaardering", "alice heeft het saldo van dave met € 150,00 verlaagd.");
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("-5")]
    public async Task TopUp_ThresholdZeroOrEmpty_TurnsTheAlertOff(string value)
    {
        Threshold(value);

        await _sut.TopUpBookedAsync("u1", "dave", 10_000m);

        await ShouldNotHaveAlerted();
    }

    [TestMethod]
    public async Task TopUp_ThresholdNotANumber_KeepsTheDefault()
    {
        Threshold("veel");

        (await _sut.GetThreshold()).Should().Be(GlobalSettingsKeys.DefaultLargeTopUpAlertThreshold);
    }

    [TestMethod]
    public async Task MemberDeleted_ByAnAdmin_NamesTheAdmin()
    {
        await _sut.MemberDeletedAsync("u1", "dave");

        await ShouldHaveAlerted("Account verwijderd", "alice heeft het account van dave verwijderd.");
    }

    [TestMethod]
    public async Task MemberDeleted_ByThemselves_SaysSo()
    {
        _actor.UserId.Returns("u1");
        _actor.UserName.Returns("dave");

        await _sut.MemberDeletedAsync("u1", "dave");

        await ShouldHaveAlerted("Account verwijderd", "dave heeft het eigen account verwijderd.");
    }

    [TestMethod]
    public async Task SecondFactorRemoved_ByTheAdminThemselves()
    {
        _actor.UserId.Returns(AdminB.Id);
        _actor.UserName.Returns(AdminB.UserName);

        await _sut.AdminSecondFactorRemovedAsync(AdminB.Id, AdminB.UserName, AdminSecondFactorChange.TwoFactorDisabled);
        await ShouldHaveAlerted("Tweestapsverificatie uitgezet", "Beheerder bob heeft tweestapsverificatie uitgezet.");

        await _sut.AdminSecondFactorRemovedAsync(AdminB.Id, AdminB.UserName, AdminSecondFactorChange.LastPasskeyRemoved);
        await _email.Received(1).SendAdminAlertAsync(AdminA.Email!, "Laatste passkey verwijderd",
            "Beheerder bob heeft de laatste passkey verwijderd.");
    }

    [TestMethod]
    public async Task WithoutASignedInActor_NamesTheActorUnknown()
    {
        _actor.UserId.ReturnsNull();
        _actor.UserName.ReturnsNull();

        await _sut.AdminRoleGrantedAsync("u1", "dave");

        await ShouldHaveAlerted("Nieuwe beheerder", "Onbekend heeft dave beheerder gemaakt.");
    }

    [TestMethod]
    public async Task WhenPushFails_TheEmailsStillGo_AndNothingIsThrown()
    {
        _notifier.NotifyManyAsync(default, default!, default!, default, default, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("push down"));

        await _sut.AdminRoleGrantedAsync("u1", "dave");

        await _email.Received(2).SendAdminAlertAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public async Task WhenOneEmailFails_TheOthersStillGo()
    {
        _email.SendAdminAlertAsync(AdminA.Email!, Arg.Any<string>(), Arg.Any<string>())
            .ThrowsAsync(new InvalidOperationException("smtp down"));

        await _sut.AdminRoleGrantedAsync("u1", "dave");

        await _email.Received(1).SendAdminAlertAsync(AdminB.Email!, Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public async Task WhenFindingTheAdminsFails_NothingIsThrown()
    {
        _roles.GetUserIdsInRoles(default!).ThrowsAsyncForAnyArgs(new InvalidOperationException("db down"));

        Func<Task> act = () => _sut.AdminRoleGrantedAsync("u1", "dave");

        await act.Should().NotThrowAsync();
        await ShouldNotHaveAlerted();
    }

    [TestMethod]
    public async Task WithoutAdmins_SendsNothing()
    {
        _roles.GetUserIdsInRoles(default!).ReturnsForAnyArgs(new List<string>());

        await _sut.AdminRoleGrantedAsync("u1", "dave");

        await ShouldNotHaveAlerted();
    }
}
