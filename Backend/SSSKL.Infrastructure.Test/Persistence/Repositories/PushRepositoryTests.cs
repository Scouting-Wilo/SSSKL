using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class PushRepositoryTests : RepositoryTest
{
    private DevicePushTokenRepository _tokens = null!;
    private NotificationPreferenceRepository _preferences = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        var factory = new MockDbContextFactory(GetOptions());
        _tokens = new DevicePushTokenRepository(factory);
        _preferences = new NotificationPreferenceRepository(factory);
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    [TestMethod]
    public async Task Tokens_UpsertTwice_KeepsOne_AndDeleteTokensRemovesThem()
    {
        await _tokens.Upsert(TestUser.Id, "t1", DevicePlatform.Android);
        await _tokens.Upsert(TestUser.Id, "t1", DevicePlatform.Android);
        await _tokens.Upsert(TestUser.Id, "t2", DevicePlatform.Ios);

        (await _tokens.GetForUser(TestUser.Id)).Select(t => t.Token).Should().BeEquivalentTo(["t1", "t2"]);

        await _tokens.DeleteTokens(["t1", "unknown"]);
        (await _tokens.GetForUser(TestUser.Id)).Should().ContainSingle().Which.Platform.Should().Be(DevicePlatform.Ios);
    }

    [TestMethod]
    public async Task Tokens_Delete_OnlyRemovesTheUsersOwnToken()
    {
        await _tokens.Upsert(TestUser.Id, "t1", DevicePlatform.Android);

        await _tokens.Delete("someone-else", "t1");
        (await _tokens.GetForUser(TestUser.Id)).Should().HaveCount(1);

        await _tokens.Delete(TestUser.Id, "t1");
        (await _tokens.GetForUser(TestUser.Id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Tokens_Upsert_MovesTheTokenToTheLastUser_AndKeepsItsRow()
    {
        var other = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "other", Name = "O", Surname = "U", Email = "" };
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            context.Users.Add(other);
            await context.SaveChangesAsync();
        }

        await _tokens.Upsert(TestUser.Id, "t1", DevicePlatform.Android);
        var first = (await _tokens.GetForUser(TestUser.Id)).Should().ContainSingle().Subject;

        await _tokens.Upsert(other.Id, "t1", DevicePlatform.Ios);

        (await _tokens.GetForUser(TestUser.Id)).Should().BeEmpty();
        var moved = (await _tokens.GetForUser(other.Id)).Should().ContainSingle().Subject;
        moved.Id.Should().Be(first.Id);
        moved.CreatedOn.Should().Be(first.CreatedOn);
        moved.Platform.Should().Be(DevicePlatform.Ios);
        moved.UpdatedOn.Should().BeOnOrAfter(first.UpdatedOn);

        // The id the upsert wrote is the one EF Core reads back, so deleting by id finds the row.
        (await _tokens.DeleteById(other.Id, moved.Id)).Should().BeTrue();
    }

    [TestMethod]
    public void SqlServerUpsert_IsOneMergeWithHoldlock_AndParameterisesEveryValue()
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var sql = DevicePushTokenRepository.SqlServerUpsert(id, "user", "token", 1, now);

        sql.Format.Should().StartWith("MERGE [DevicePushToken] WITH (HOLDLOCK)").And.NotContain("token'");
        sql.GetArguments().Should().BeEquivalentTo(new object[] { "token", "user", 1, now, id, now, 1, "token", now, "user" },
            o => o.WithStrictOrdering());
    }

    [TestMethod]
    public async Task Tokens_Upsert_OnOtherProviders_InsertsThenMoves()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var tokens = new DevicePushTokenRepository(new MockDbContextFactory(options));

        await tokens.Upsert("a", "t1", DevicePlatform.Android);
        await tokens.Upsert("b", "t1", DevicePlatform.Ios);

        (await tokens.GetForUser("a")).Should().BeEmpty();
        (await tokens.GetForUser("b")).Should().ContainSingle().Which.Platform.Should().Be(DevicePlatform.Ios);
    }

    [TestMethod]
    public async Task Preferences_Set_UpdatesExisting_AndReportsOptOuts()
    {
        await _preferences.Set(TestUser.Id, new Dictionary<NotificationType, bool> { [NotificationType.Quotes] = false });
        await _preferences.Set(TestUser.Id, new Dictionary<NotificationType, bool>
        {
            [NotificationType.Quotes] = false,
            [NotificationType.Orders] = true
        });

        (await _preferences.GetForUser(TestUser.Id)).Should().HaveCount(2);
        (await _preferences.GetUserIdsWithPushDisabled(NotificationType.Quotes, [TestUser.Id, "other"]))
            .Should().BeEquivalentTo([TestUser.Id]);
        (await _preferences.GetUserIdsWithPushDisabled(NotificationType.Orders, [TestUser.Id])).Should().BeEmpty();
        (await _preferences.GetUserIdsWithPushDisabled(NotificationType.Quotes, [])).Should().BeEmpty();
    }
}
