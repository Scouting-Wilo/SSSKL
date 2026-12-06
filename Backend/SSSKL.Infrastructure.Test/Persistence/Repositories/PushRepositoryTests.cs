using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Entities;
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
