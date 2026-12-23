using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class AdminOverviewIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Admin_SeesTodoAndTreasury()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        await CreateUserAsync(Roles.Guest);
        await CreateUserAsync(Roles.User, saldo: -4m);

        var todo = await admin.GetFromJsonAsync<AdminTodoDto>("/api/v1/admin/todo", CT);
        todo!.PendingAccounts.Should().BeGreaterThanOrEqualTo(1);
        todo.MembersBelowMinimum.Should().BeGreaterThanOrEqualTo(1);

        var treasury = await admin.GetFromJsonAsync<TreasuryDto>("/api/v1/admin/treasury?months=6", CT);
        treasury!.Months.Should().HaveCount(6);
        treasury.Debtors.Should().Contain(d => d.Saldo == -4m);
        treasury.TotalDebt.Should().BeGreaterThanOrEqualTo(4m);

        (await admin.GetAsync("/api/v1/admin/treasury?months=99", CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
