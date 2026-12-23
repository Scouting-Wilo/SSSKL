using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.Admin.Queries.GetAdminTodo;
using SSSKL.Application.Features.Admin.Queries.GetTreasury;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Admin;

[TestClass]
public class AdminOverviewHandlerTests
{
    private readonly IAdminOverviewRepository _overview = Substitute.For<IAdminOverviewRepository>();
    private readonly IGlobalSettingRepository _settings = Substitute.For<IGlobalSettingRepository>();

    [TestMethod]
    public async Task Todo_UsesTheSettings_AndAddsUp()
    {
        _settings.GetByKey(GlobalSettingsKeys.MinimumSaldo).Returns(new GlobalSetting { Key = GlobalSettingsKeys.MinimumSaldo, Value = "-10" });
        _settings.GetByKey(GlobalSettingsKeys.LowStockThreshold).Returns(new GlobalSetting { Key = GlobalSettingsKeys.LowStockThreshold, Value = "3" });
        _overview.GetTodoCounts(3, -10m).Returns(new AdminTodoCounts(2, 1, 4, 3, 5));

        var result = await new GetAdminTodoHandler(_overview, _settings).Handle(new GetAdminTodoQuery(), CancellationToken.None);

        result.PendingAccounts.Should().Be(2);
        result.MembersBelowMinimum.Should().Be(5);
        result.MinimumSaldo.Should().Be(-10m);
        result.LowStockThreshold.Should().Be(3);
        result.Total.Should().Be(15);
    }

    [TestMethod]
    public async Task Todo_WithoutAMinimum_CountsNegativeSaldos()
    {
        _overview.GetTodoCounts(Product.DefaultLowStockThreshold, 0m).Returns(new AdminTodoCounts(0, 0, 0, 0, 2));

        var result = await new GetAdminTodoHandler(_overview, _settings).Handle(new GetAdminTodoQuery(), CancellationToken.None);

        result.MinimumSaldo.Should().BeNull();
        result.MembersBelowMinimum.Should().Be(2);
    }

    [TestMethod]
    public async Task Treasury_GroupsByClubMonth_NewestFirst()
    {
        // 23 Dec 2026; three months: Oct, Nov, Dec (club time, UTC+1 in winter).
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        _overview.GetMembersBelow(0m).Returns([new MemberSaldo("d", "Daan", "Visser", "daan", -12.5m, null, null)]);
        _overview.GetTotalSaldo().Returns(87.5m);
        _overview.GetOrdersSince(new DateTime(2026, 9, 30, 22, 0, 0)).Returns(
        [
            new MoneyMovement(new DateTime(2026, 10, 31, 23, 30, 0, DateTimeKind.Utc), 2m, 2), // 1 Nov 00:30 club time
            new MoneyMovement(new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc), 3m, 1),
        ]);
        _overview.GetTopUpsSince(Arg.Any<DateTime>()).Returns(
        [
            new MoneyMovement(new DateTime(2026, 10, 10, 18, 0, 0, DateTimeKind.Utc), 50m, 0),
            new MoneyMovement(new DateTime(2026, 10, 11, 18, 0, 0, DateTimeKind.Utc), -10m, 0),
        ]);

        var result = await new GetTreasuryHandler(_overview, time).Handle(new GetTreasuryQuery(3), CancellationToken.None);

        result.Months.Select(m => m.Month).Should().Equal("2026-12", "2026-11", "2026-10");
        result.Months[1].Revenue.Should().Be(2m);
        result.Months[1].Items.Should().Be(2);
        result.Months[0].Revenue.Should().Be(3m);
        result.Months[2].TopUps.Should().Be(50m);
        result.Months[2].Charges.Should().Be(10m);
        result.TotalSaldo.Should().Be(87.5m);
        result.TotalDebt.Should().Be(12.5m);
        result.TotalCredit.Should().Be(100m);
        result.Debtors.Should().ContainSingle().Which.FullName.Should().Be("Daan V");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(25)]
    public async Task Treasury_RefusesOddPeriods(int months)
    {
        await new GetTreasuryHandler(_overview, TimeProvider.System)
            .Invoking(h => h.Handle(new GetTreasuryQuery(months), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
    }
}
