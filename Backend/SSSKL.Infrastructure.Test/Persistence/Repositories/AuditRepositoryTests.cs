using AwesomeAssertions;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class AuditRepositoryTests : RepositoryTest
{
    private AuditRepository _sut = null!;
    private static readonly DateTime Day = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);

    [TestInitialize]
    public async Task TestInitialize()
    {
        InitializeDatabase();
        _sut = new AuditRepository(new MockDbContextFactory(GetOptions()));

        await _sut.Create(Entry("TopUp.Created", Day.AddHours(1), actor: "admin", target: "u1", amount: 10m));
        await _sut.Create(Entry("TopUp.Deleted", Day.AddHours(2), actor: "admin", target: "u2", amount: -5m));
        await _sut.Create(Entry("Product.Updated", Day.AddHours(3), actor: "admin2"));
        await _sut.Create(Entry("Order.Deleted", Day.AddDays(-1), actor: "u1", target: "u1", amount: 2m));
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    private static AuditEntry Entry(string action, DateTime on, string? actor = null, string? target = null, decimal? amount = null) => new()
    {
        Action = action,
        TargetType = action.Split('.')[0],
        CreatedOn = on,
        ActorId = actor,
        TargetUserId = target,
        Amount = amount
    };

    [TestMethod]
    public async Task GetPaged_WithoutFilters_ReturnsNewestFirst()
    {
        var items = await _sut.GetPaged(new AuditFilter(), 0, 10);

        items.Select(e => e.Action).Should().Equal("Product.Updated", "TopUp.Deleted", "TopUp.Created", "Order.Deleted");
        items[0].CreatedOn.Kind.Should().Be(DateTimeKind.Utc);
        (await _sut.GetCount(new AuditFilter())).Should().Be(4);
    }

    [TestMethod]
    public async Task GetPaged_ByCategory_MatchesTheActionPrefix()
    {
        var filter = new AuditFilter(Category: "TopUp");

        (await _sut.GetPaged(filter, 0, 10)).Select(e => e.Action).Should().Equal("TopUp.Deleted", "TopUp.Created");
        (await _sut.GetCount(filter)).Should().Be(2);
    }

    [TestMethod]
    public async Task GetPaged_ByUser_MatchesActorOrTarget()
    {
        var items = await _sut.GetPaged(new AuditFilter(UserId: "u1"), 0, 10);

        items.Select(e => e.Action).Should().Equal("TopUp.Created", "Order.Deleted");
    }

    [TestMethod]
    public async Task GetPaged_ByPeriod_IncludesFromAndExcludesTo()
    {
        var filter = new AuditFilter(From: Day.AddHours(1), To: Day.AddHours(3));

        (await _sut.GetPaged(filter, 0, 10)).Select(e => e.Action).Should().Equal("TopUp.Deleted", "TopUp.Created");
    }

    [TestMethod]
    public async Task GetPaged_Pages()
    {
        (await _sut.GetPaged(new AuditFilter(), 1, 2)).Select(e => e.Action).Should().Equal("TopUp.Deleted", "TopUp.Created");
    }
}
