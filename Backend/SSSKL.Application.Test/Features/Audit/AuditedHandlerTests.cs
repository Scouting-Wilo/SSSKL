using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Audit.Queries.GetAuditEntries;
using SSSKL.Application.Features.Orders.Commands.DeleteOrder;
using SSSKL.Application.Features.Products.Commands.UpdateProduct;
using SSSKL.Application.Features.Settings.Commands.UpdateGlobalSetting;
using SSSKL.Application.Features.TopUps.Commands.CreateTopUp;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Audit;

/// <summary>What the handlers write to the audit log.</summary>
[TestClass]
public class AuditedHandlerTests
{
    private IAuditLog _audit = null!;
    private readonly List<AuditRecord> _records = [];

    [TestInitialize]
    public void TestInitialize()
    {
        _audit = Substitute.For<IAuditLog>();
        _audit.RecordAsync(Arg.Do<AuditRecord>(_records.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [TestMethod]
    public async Task CreateTopUp_RecordsTheAmountAndMember()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        var user = new ApplicationUser { Id = "u1", UserName = "jan" };
        users.GetByUsername("jan").Returns(user);
        var sut = new CreateTopUpHandler(Substitute.For<ITopUpRepository>(), users, Substitute.For<IDomainEventDispatcher>(), _audit, Substitute.For<IAdminAlerts>());

        var topUp = await sut.Handle(new CreateTopUpCommand("jan", 20m), CancellationToken.None);

        var record = _records.Should().ContainSingle().Subject;
        record.Action.Should().Be(AuditActions.TopUpCreated);
        record.TargetId.Should().Be(topUp.Id.ToString());
        record.TargetUserId.Should().Be("u1");
        record.Amount.Should().Be(20m);
    }

    [TestMethod]
    public async Task DeleteOrder_ByAdmin_RecordsTheRefund()
    {
        var orders = Substitute.For<IOrderRepository>();
        var order = new Order { User = new ApplicationUser { Id = "u1", UserName = "jan" }, ProductNaam = "Cola", Amount = 2, Paid = 3m };
        orders.GetById(order.Id).Returns(order);
        var sut = new DeleteOrderHandler(orders, Substitute.For<IUserStatRepository>(), Substitute.For<IGlobalSettingRepository>(), TimeProvider.System, _audit);

        await sut.Handle(new DeleteOrderCommand(order.Id, "admin-id", IsAdmin: true), CancellationToken.None);

        var record = _records.Should().ContainSingle().Subject;
        record.Action.Should().Be(AuditActions.OrderDeleted);
        record.TargetName.Should().Be("2 × Cola");
        record.TargetUserId.Should().Be("u1");
        record.Amount.Should().Be(3m);
    }

    [TestMethod]
    public async Task UpdateProduct_RecordsOnlyTheChangedValues()
    {
        var products = Substitute.For<IProductRepository>();
        var product = new Product { Name = "Cola", Description = "", Price = 1.5m, Stock = 10, EnableLeaderboard = true };
        products.GetById(product.Id).Returns(product);
        var sut = new UpdateProductHandler(products, Substitute.For<IProductCategoryRepository>(), _audit);

        await sut.Handle(new UpdateProductCommand(product.Id, new ProductUpdateDto
        {
            Id = product.Id, Name = "Cola", Price = 1.75m, Stock = 10, EnableLeaderboard = true
        }), CancellationToken.None);

        var record = _records.Should().ContainSingle().Subject;
        record.Action.Should().Be(AuditActions.ProductUpdated);
        record.Before.Should().BeEquivalentTo(new Dictionary<string, object?> { ["price"] = 1.5m });
        record.After.Should().BeEquivalentTo(new Dictionary<string, object?> { ["price"] = 1.75m });
    }

    [TestMethod]
    public async Task UpdateProduct_WithoutChanges_RecordsNothing()
    {
        var products = Substitute.For<IProductRepository>();
        var product = new Product { Name = "Cola", Description = "", Price = 1.5m, Stock = 10, EnableLeaderboard = true };
        products.GetById(product.Id).Returns(product);

        await new UpdateProductHandler(products, Substitute.For<IProductCategoryRepository>(), _audit).Handle(new UpdateProductCommand(product.Id, new ProductUpdateDto
        {
            Id = product.Id, Name = "Cola", Price = 1.5m, Stock = 10, EnableLeaderboard = true
        }), CancellationToken.None);

        _records.Should().BeEmpty();
    }

    [TestMethod]
    public async Task UpdateGlobalSetting_RecordsTheOldAndNewValue()
    {
        var settings = Substitute.For<IGlobalSettingRepository>();
        settings.GetByKey(GlobalSettingsKeys.MinimumSaldo).Returns(new GlobalSetting { Key = GlobalSettingsKeys.MinimumSaldo, Value = "0" });

        await new UpdateGlobalSettingHandler(settings, _audit)
            .Handle(new UpdateGlobalSettingCommand(GlobalSettingsKeys.MinimumSaldo, "-10"), CancellationToken.None);

        var record = _records.Should().ContainSingle().Subject;
        record.TargetId.Should().Be(GlobalSettingsKeys.MinimumSaldo);
        AuditLog.Serialize(record.Before).Should().Be("{\"value\":\"0\"}");
        AuditLog.Serialize(record.After).Should().Be("{\"value\":\"-10\"}");
    }

    [TestMethod]
    public async Task UpdateGlobalSetting_ForASecret_MasksTheValues()
    {
        var settings = Substitute.For<IGlobalSettingRepository>();
        settings.GetByKey(GlobalSettingsKeys.EmailSmtpPassword).Returns(new GlobalSetting { Key = GlobalSettingsKeys.EmailSmtpPassword, Value = "old-secret" });

        await new UpdateGlobalSettingHandler(settings, _audit)
            .Handle(new UpdateGlobalSettingCommand(GlobalSettingsKeys.EmailSmtpPassword, "new-secret"), CancellationToken.None);

        var record = _records.Should().ContainSingle().Subject;
        AuditLog.Serialize(record.Before).Should().NotContain("old-secret");
        AuditLog.Serialize(record.After).Should().NotContain("new-secret");
    }

    [TestMethod]
    public async Task UpdateGlobalSetting_WithTheSameValue_RecordsNothing()
    {
        var settings = Substitute.For<IGlobalSettingRepository>();
        settings.GetByKey("Key").Returns(new GlobalSetting { Key = "Key", Value = "same" });

        await new UpdateGlobalSettingHandler(settings, _audit).Handle(new UpdateGlobalSettingCommand("Key", "same"), CancellationToken.None);

        _records.Should().BeEmpty();
    }

    [TestMethod]
    public async Task GetAuditEntries_PassesTheFiltersAndClampsTake()
    {
        var repository = Substitute.For<IAuditRepository>();
        repository.GetPaged(Arg.Any<AuditFilter>(), Arg.Any<int>(), Arg.Any<int>()).Returns(new List<AuditEntry>
        {
            new() { Action = AuditActions.TopUpCreated, TargetType = "TopUp", Amount = 5m }
        });
        repository.GetCount(Arg.Any<AuditFilter>()).Returns(1);
        var from = new DateTime(2026, 12, 1);

        var result = await new GetAuditEntriesHandler(repository)
            .Handle(new GetAuditEntriesQuery("TopUp", "u1", from, null, -5, 1000), CancellationToken.None);

        result.TotalCount.Should().Be(1);
        result.Items.Should().ContainSingle().Which.Category.Should().Be("TopUp");
        await repository.Received(1).GetPaged(
            Arg.Is<AuditFilter>(f => f.Category == "TopUp" && f.UserId == "u1" && f.From == from && f.From!.Value.Kind == DateTimeKind.Utc && f.To == null),
            0, 25);
    }

    [TestMethod]
    public async Task GetAuditEntries_WithAnUnknownCategory_Throws()
    {
        var act = () => new GetAuditEntriesHandler(Substitute.For<IAuditRepository>())
            .Handle(new GetAuditEntriesQuery("Nope", null, null, null, 0, 25), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task GetAuditEntries_WithFromAfterTo_Throws()
    {
        var act = () => new GetAuditEntriesHandler(Substitute.For<IAuditRepository>())
            .Handle(new GetAuditEntriesQuery(null, null, new DateTime(2026, 12, 8), new DateTime(2026, 12, 1), 0, 25), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
