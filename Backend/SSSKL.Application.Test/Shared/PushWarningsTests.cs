using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Shared;

[TestClass]
public class PushWarningsTests
{
    private IGlobalSettingRepository _settings = null!;
    private IApplicationUserRepository _users = null!;
    private IRoleRepository _roles = null!;
    private IUserNotifier _notifier = null!;
    private PushWarnings _sut = null!;

    [TestInitialize]
    public void Init()
    {
        _settings = Substitute.For<IGlobalSettingRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _roles = Substitute.For<IRoleRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _sut = new PushWarnings(_settings, _users, _roles, _notifier);
    }

    private void Setting(string key, string value) =>
        _settings.GetByKey(key).Returns(new GlobalSetting { Key = key, Value = value });

    [TestMethod]
    public async Task CheckBalances_OnlyWarnsWhenCrossingTheThreshold()
    {
        Setting(GlobalSettingsKeys.LowBalanceThreshold, "2,50");

        await _sut.CheckBalancesAsync([
            new BalanceChange("crossed", 3m, 2m),
            new BalanceChange("already-low", 2m, 1m),
            new BalanceChange("still-fine", 10m, 8m),
            new BalanceChange("negative", 1m, -1m)
        ]);

        await _notifier.Received(1).NotifyAsync("crossed", "Je saldo is laag", Arg.Is<string>(m => m.Contains("2,00")),
            "/orders/saldo?opwaarderen=1", true, NotificationType.LowBalance);
        await _notifier.DidNotReceive().NotifyAsync("already-low", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
        await _notifier.DidNotReceive().NotifyAsync("still-fine", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
        await _notifier.DidNotReceive().NotifyAsync("negative", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
        await _users.Received(1).SetLowBalanceNotifiedOn(Arg.Is<IEnumerable<string>>(ids => ids.Single() == "crossed"), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task CheckBalances_WithoutSetting_UsesDefault_AndSaysNegative()
    {
        await _sut.CheckBalancesAsync([new BalanceChange("u", GlobalSettingsKeys.DefaultLowBalanceThreshold, -0.5m)]);

        await _notifier.Received(1).NotifyAsync("u", "Je saldo is negatief", Arg.Any<string>(), "/orders/saldo?opwaarderen=1", true, NotificationType.LowBalance);
    }

    [TestMethod]
    public async Task CheckBalances_NobodyCrossed_DoesNotTouchUsers()
    {
        await _sut.CheckBalancesAsync([new BalanceChange("u", 100m, 99m)]);

        await _users.DidNotReceiveWithAnyArgs().SetLowBalanceNotifiedOn(default!, default);
    }

    [TestMethod]
    public async Task RemindNegativeBalances_MarksThenNotifies()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        _users.GetIdsWithSaldoBelowNotNotifiedSince(0m, now.AddDays(-7)).Returns(["u1"]);
        _users.GetByIds(Arg.Any<IEnumerable<string>>()).Returns([new ApplicationUser { Id = "u1", Saldo = -4.25m }]);

        await _sut.RemindNegativeBalancesAsync(now);

        await _users.Received(1).SetLowBalanceNotifiedOn(Arg.Is<IEnumerable<string>>(ids => ids.Single() == "u1"), now);
        await _notifier.Received(1).NotifyAsync("u1", "Je saldo is negatief", Arg.Is<string>(m => m.Contains("4,25")),
            "/orders/saldo?opwaarderen=1", true, NotificationType.LowBalance);
    }

    [TestMethod]
    public async Task RemindNegativeBalances_UsesTheReminderThreshold()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        Setting(GlobalSettingsKeys.SaldoReminderThreshold, "-20");

        await _sut.RemindNegativeBalancesAsync(now);

        await _users.Received(1).GetIdsWithSaldoBelowNotNotifiedSince(-20m, now.AddDays(-7));
        await _users.DidNotReceiveWithAnyArgs().SetLowBalanceNotifiedOn(default!, default);
    }

    [TestMethod]
    public async Task RemindNegativeBalances_PositiveThreshold_SaysLow()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        Setting(GlobalSettingsKeys.SaldoReminderThreshold, "5");
        _users.GetIdsWithSaldoBelowNotNotifiedSince(5m, Arg.Any<DateTime>()).Returns(["u1"]);
        _users.GetByIds(Arg.Any<IEnumerable<string>>()).Returns([new ApplicationUser { Id = "u1", Saldo = 2m }]);

        await _sut.RemindNegativeBalancesAsync(now);

        await _notifier.Received(1).NotifyAsync("u1", "Je saldo is laag", Arg.Any<string>(), Arg.Any<string>(), true, NotificationType.LowBalance);
    }

    [TestMethod]
    public async Task CheckStock_NotifiesAdminsOnceWhenReachingThreshold()
    {
        Setting(GlobalSettingsKeys.LowStockThreshold, "3");
        _roles.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(["admin"]);
        var reached = new Product { Name = "Cola", Stock = 3 };
        var empty = new Product { Name = "Bier", Stock = 0 };
        var alreadyLow = new Product { Name = "Chips", Stock = 1 };

        await _sut.CheckStockAsync([new StockChange(reached, 4), new StockChange(empty, 5), new StockChange(alreadyLow, 2)]);

        await _notifier.Received(1).NotifyManyAsync(Arg.Any<IEnumerable<string>?>(), "Voorraad bijna op",
            "Nog 3 × Cola op voorraad.", "/admin/products", true, NotificationType.LowStock);
        await _notifier.Received(1).NotifyManyAsync(Arg.Any<IEnumerable<string>?>(), "Voorraad bijna op",
            "Bier is op.", "/admin/products", true, NotificationType.LowStock);
        await _notifier.DidNotReceive().NotifyManyAsync(Arg.Any<IEnumerable<string>?>(), Arg.Any<string>(),
            Arg.Is<string>(m => m.Contains("Chips")), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
    }

    [TestMethod]
    public async Task CheckStock_InvalidSetting_UsesDefaultFive()
    {
        Setting(GlobalSettingsKeys.LowStockThreshold, "veel");
        _roles.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(["admin"]);

        await _sut.CheckStockAsync([new StockChange(new Product { Name = "Cola", Stock = 5 }, 6)]);

        await _notifier.ReceivedWithAnyArgs(1).NotifyManyAsync(default, default!, default!, default, default, default);
    }

    [TestMethod]
    public async Task CheckStock_UntrackedProduct_SendsNothing()
    {
        _roles.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(["admin"]);

        await _sut.CheckStockAsync([new StockChange(new Product { Name = "Water", Stock = 0, TrackStock = false }, 6)]);

        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!, default, default, default);
        await _roles.DidNotReceiveWithAnyArgs().GetUserIdsInRoles(default!);
    }

    [TestMethod]
    [DataRow("5", 5)]
    [DataRow(" 2.5 ", 2.5)]
    [DataRow("2,5", 2.5)]
    [DataRow("-10", -10)]
    public void TryParseDecimal_AcceptsDotAndComma(string input, double expected)
    {
        PushWarnings.TryParseDecimal(input, out var value).Should().BeTrue();
        value.Should().Be((decimal)expected);
    }
}
