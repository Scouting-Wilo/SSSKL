using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.ReturnsExtensions;
using SSSKL.Application.Features.Maintenance;
using SSSKL.Application.Features.Maintenance.Commands.ApplyRetention;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Maintenance;

[TestClass]
public class ApplyRetentionHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 3, 0, 0, DateTimeKind.Utc);

    private IGlobalSettingRepository _settings = null!;
    private INotificationRepository _notifications = null!;
    private IAuditRepository _audit = null!;
    private IDevicePushTokenRepository _tokens = null!;
    private IApplicationUserRepository _users = null!;
    private UserManager<ApplicationUser> _userManager = null!;
    private IAuditLog _auditLog = null!;
    private IEventPhotoRepository _photos = null!;
    private IBlobStorageAgent _blobs = null!;
    private readonly Dictionary<string, string> _values = new();

    [TestInitialize]
    public void Init()
    {
        _settings = Substitute.For<IGlobalSettingRepository>();
        _settings.GetByKey(Arg.Any<string>()).Returns(ci =>
            _values.TryGetValue(ci.Arg<string>(), out var value) ? new GlobalSetting { Key = ci.Arg<string>(), Value = value } : null);
        _notifications = Substitute.For<INotificationRepository>();
        _audit = Substitute.For<IAuditRepository>();
        _tokens = Substitute.For<IDevicePushTokenRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _users.GetUnconfirmedIdsWithoutHistory(Arg.Any<DateTime>()).Returns([]);
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        _auditLog = Substitute.For<IAuditLog>();
        _photos = Substitute.For<IEventPhotoRepository>();
        _photos.GetCreatedBefore(Arg.Any<DateTime>()).Returns([]);
        _blobs = Substitute.For<IBlobStorageAgent>();
    }

    private async Task<RetentionResult> Run() =>
        await new ApplyRetentionHandler(_settings, _notifications, _audit, _tokens, _users, _photos, _blobs, _userManager, _auditLog,
                NullLogger<ApplyRetentionHandler>.Instance)
            .Handle(new ApplyRetentionCommand(Now), CancellationToken.None);

    [TestMethod]
    public async Task Defaults_UseTheDocumentedPeriods()
    {
        await Run();

        await _notifications.Received(1).DeleteCreatedBefore(Now.AddDays(-180));
        await _audit.Received(1).DeleteCreatedBefore(Now.AddDays(-730));
        await _tokens.Received(1).DeleteNotUpdatedSince(Now.AddDays(-180));
        await _users.Received(1).GetUnconfirmedIdsWithoutHistory(Now.AddDays(-7));
        // Event photos are kept until an admin sets a period.
        await _photos.DidNotReceiveWithAnyArgs().GetCreatedBefore(default);
    }

    [TestMethod]
    public async Task EventPhotos_OlderThanThePeriod_GoWithTheirFiles()
    {
        _values[GlobalSettingsKeys.RetentionEventPhotosDays] = "365";
        var photo = new EventPhoto { Id = Guid.NewGuid(), FileName = "p.jpg", ThumbnailFileName = "p-thumb.jpg" };
        _photos.GetCreatedBefore(Now.AddDays(-365)).Returns([photo]);

        var result = await Run();

        result.EventPhotos.Should().Be(1);
        await _photos.Received(1).Delete(photo.Id);
        await _blobs.Received(1).DeleteFileToBlobAsync("p.jpg");
        await _blobs.Received(1).DeleteFileToBlobAsync("p-thumb.jpg");
    }

    [TestMethod]
    public async Task Settings_OverrideThePeriods_ZeroKeepsForever_InvalidFallsBack()
    {
        _values[GlobalSettingsKeys.RetentionNotificationsDays] = " 30 ";
        _values[GlobalSettingsKeys.RetentionAuditDays] = "0";
        _values[GlobalSettingsKeys.RetentionPushTokensDays] = "-5";
        _values[GlobalSettingsKeys.RetentionUnconfirmedAccountDays] = "veel";

        await Run();

        await _notifications.Received(1).DeleteCreatedBefore(Now.AddDays(-30));
        await _audit.DidNotReceiveWithAnyArgs().DeleteCreatedBefore(default);
        await _tokens.Received(1).DeleteNotUpdatedSince(Now.AddDays(-GlobalSettingsKeys.DefaultRetentionPushTokensDays));
        await _users.Received(1).GetUnconfirmedIdsWithoutHistory(Now.AddDays(-GlobalSettingsKeys.DefaultRetentionUnconfirmedAccountDays));
    }

    [TestMethod]
    public async Task HugePeriod_IsCapped_InsteadOfOverflowing()
    {
        _values[GlobalSettingsKeys.RetentionAuditDays] = "2000000000";

        await Run();

        await _audit.Received(1).DeleteCreatedBefore(Now.AddDays(-ApplyRetentionHandler.MaxDays));
    }

    [TestMethod]
    public async Task DeletesUnconfirmedAccounts_ThroughUserManager_SkipsConfirmedAndFailures()
    {
        var stale = new ApplicationUser { Id = "stale", UserName = "stale" };
        var confirmedSince = new ApplicationUser { Id = "confirmed", UserName = "confirmed", EmailConfirmed = true };
        var stuck = new ApplicationUser { Id = "stuck", UserName = "stuck" };
        _users.GetUnconfirmedIdsWithoutHistory(Arg.Any<DateTime>()).Returns(["stale", "confirmed", "stuck", "gone"]);
        _userManager.FindByIdAsync("stale").Returns(stale);
        _userManager.FindByIdAsync("confirmed").Returns(confirmedSince);
        _userManager.FindByIdAsync("stuck").Returns(stuck);
        _userManager.FindByIdAsync("gone").ReturnsNull();
        _userManager.DeleteAsync(stale).Returns(IdentityResult.Success);
        _userManager.DeleteAsync(stuck).Returns(IdentityResult.Failed(new IdentityError { Description = "nope" }));

        var result = await Run();

        result.UnconfirmedAccounts.Should().Be(1);
        await _userManager.Received(1).DeleteAsync(stale);
        await _userManager.DidNotReceive().DeleteAsync(confirmedSince);
    }

    [TestMethod]
    public async Task RecordsOneAuditEntry_WithTheCounts_WhenSomethingWasDeleted()
    {
        _notifications.DeleteCreatedBefore(Arg.Any<DateTime>()).Returns(12);
        _tokens.DeleteNotUpdatedSince(Arg.Any<DateTime>()).Returns(2);

        var result = await Run();

        result.Should().Be(new RetentionResult(12, 0, 2, 0));
        await _auditLog.Received(1).RecordAsync(
            Arg.Is<AuditRecord>(r => r.Action == AuditActions.MaintenanceRetention
                                     && AuditCategory(r) == "Maintenance"
                                     && r.After!.ToString()!.Contains("notifications = 12")),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task NothingDeleted_RecordsNoAuditEntry()
    {
        var result = await Run();

        result.Total.Should().Be(0);
        await _auditLog.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [TestMethod]
    public async Task AFailingStep_DoesNotStopTheOthers()
    {
        _notifications.DeleteCreatedBefore(Arg.Any<DateTime>()).ThrowsAsync(new InvalidOperationException("db down"));
        _audit.DeleteCreatedBefore(Arg.Any<DateTime>()).Returns(3);

        var result = await Run();

        result.Should().Be(new RetentionResult(0, 3, 0, 0));
        await _tokens.ReceivedWithAnyArgs(1).DeleteNotUpdatedSince(default);
        await _users.ReceivedWithAnyArgs(1).GetUnconfirmedIdsWithoutHistory(default);
    }

    [TestMethod]
    public async Task RetentionSettings_Read_ReturnsDefaultsWhenUnset()
    {
        var periods = await RetentionSettings.Read(_settings);

        periods.Should().Be(new RetentionPeriods(180, 730, 180, 7));
    }

    private static string AuditCategory(AuditRecord record) => AuditActions.CategoryOf(record.Action);
}
