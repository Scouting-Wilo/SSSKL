using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.ReturnsExtensions;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Shared;

[TestClass]
public class AuditLogTests
{
    private IAuditRepository _repository = null!;
    private ICurrentActor _actor = null!;
    private AuditLog _sut = null!;
    private readonly DateTimeOffset _now = new(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);

    [TestInitialize]
    public void TestInitialize()
    {
        _repository = Substitute.For<IAuditRepository>();
        _actor = Substitute.For<ICurrentActor>();
        _actor.UserId.Returns("admin-id");
        _actor.UserName.Returns("admin");
        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(_now);
        _sut = new AuditLog(_repository, _actor, time, NullLogger<AuditLog>.Instance);
    }

    [TestMethod]
    public async Task RecordAsync_StoresTheActorTimeAndJsonValues()
    {
        await _sut.RecordAsync(new AuditRecord("TopUp.Created", "TopUp", "t1")
        {
            TargetUserId = "u1",
            TargetUserName = "jan",
            Amount = 12.5m,
            Before = new { saldo = 1m },
            After = new { saldo = 13.5m, note = "café" }
        });

        await _repository.Received(1).Create(Arg.Is<AuditEntry>(e =>
            e.ActorId == "admin-id" &&
            e.ActorName == "admin" &&
            e.CreatedOn == _now.UtcDateTime &&
            e.Action == "TopUp.Created" &&
            e.TargetType == "TopUp" &&
            e.TargetId == "t1" &&
            e.TargetUserId == "u1" &&
            e.TargetUserName == "jan" &&
            e.Amount == 12.5m &&
            e.Before == "{\"saldo\":1}" &&
            e.After == "{\"saldo\":13.5,\"note\":\"café\"}"));
    }

    [TestMethod]
    public async Task RecordAsync_WithoutASignedInUser_StoresNoActor()
    {
        _actor.UserId.ReturnsNull();
        _actor.UserName.ReturnsNull();

        await _sut.RecordAsync(new AuditRecord("Setting.Updated", "GlobalSetting", "Key"));

        await _repository.Received(1).Create(Arg.Is<AuditEntry>(e => e.ActorId == null && e.ActorName == null && e.Before == null));
    }

    [TestMethod]
    public async Task RecordAsync_WhenTheRepositoryFails_DoesNotThrow()
    {
        _repository.Create(Arg.Any<AuditEntry>()).ThrowsAsync(new InvalidOperationException("db down"));

        var act = () => _sut.RecordAsync(new AuditRecord("TopUp.Created", "TopUp"));

        await act.Should().NotThrowAsync();
    }

    [TestMethod]
    public async Task RecordAsync_WhenCancelled_Throws()
    {
        _repository.Create(Arg.Any<AuditEntry>()).ThrowsAsync(new OperationCanceledException());

        var act = () => _sut.RecordAsync(new AuditRecord("TopUp.Created", "TopUp"));

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [TestMethod]
    public void Serialize_CutsLongValues()
    {
        var json = AuditLog.Serialize(new { text = new string('x', 10_000) });

        json!.Length.Should().Be(AuditLog.MaxValueLength);
    }

    [TestMethod]
    public void Changes_KeepsOnlyChangedValues()
    {
        var before = new Dictionary<string, object?> { ["name"] = "Cola", ["price"] = 1.5m, ["stock"] = 10 };
        var after = new Dictionary<string, object?> { ["name"] = "Cola", ["price"] = 1.75m, ["stock"] = 10 };

        var changes = AuditDiff.Changes(before, after);

        changes.Should().NotBeNull();
        var (changedBefore, changedAfter) = changes ?? throw new AssertFailedException("Expected changes.");
        changedBefore.Should().BeEquivalentTo(new Dictionary<string, object?> { ["price"] = 1.5m });
        changedAfter.Should().BeEquivalentTo(new Dictionary<string, object?> { ["price"] = 1.75m });
    }

    [TestMethod]
    public void Changes_WhenNothingChanged_ReturnsNull()
    {
        var values = new Dictionary<string, object?> { ["name"] = "Cola", ["description"] = null };

        AuditDiff.Changes(values, new Dictionary<string, object?>(values)).Should().BeNull();
    }
}
