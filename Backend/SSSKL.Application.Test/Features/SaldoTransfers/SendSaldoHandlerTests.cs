using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Application.Features.SaldoTransfers.Commands.SendSaldo;
using SSSKL.Application.Features.SaldoTransfers.Queries.GetPersonalSaldoTransfers;
using SSSKL.Application.Features.SaldoTransfers.Queries.GetSaldoTransferRecipients;
using SSSKL.Application.Shared;
using SSSKL.Application.Validators.SaldoTransfers;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.SaldoTransfers;

[TestClass]
public class SendSaldoHandlerTests
{
    private IApplicationUserRepository _users = null!;
    private ISaldoTransferRepository _transfers = null!;
    private IUserNotifier _notifier = null!;
    private IAuditLog _audit = null!;
    private IAdminAlerts _alerts = null!;
    private readonly ApplicationUser _anna = new() { Id = "anna", UserName = "anna", Name = "Anna", Surname = "Smit", Saldo = 30m };
    private readonly ApplicationUser _bram = new() { Id = "bram", UserName = "bram", Name = "Bram", Saldo = 5m };

    [TestInitialize]
    public void Setup()
    {
        _users = Substitute.For<IApplicationUserRepository>();
        _transfers = Substitute.For<ISaldoTransferRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _audit = Substitute.For<IAuditLog>();
        _alerts = Substitute.For<IAdminAlerts>();
        _users.GetConsumerIds().Returns(["anna", "bram"]);
        _users.GetByIds(Arg.Any<IEnumerable<string>>())
            .Returns(ci => new[] { _anna, _bram }.Where(u => ci.Arg<IEnumerable<string>>().Contains(u.Id)).ToList());
        _transfers.Create(Arg.Any<SaldoTransfer>()).Returns(ci => ci.Arg<SaldoTransfer>());
    }

    private SendSaldoHandler Handler() =>
        new(new SaldoTransferCreateDtoValidator(), _users, _transfers, _notifier, _audit, _alerts, NullLogger<SendSaldoHandler>.Instance);

    private static SaldoTransferCreateDto Dto(string recipient = "bram", decimal amount = 7.5m, string? message = "  Pizza ") =>
        new() { RecipientId = recipient, Amount = amount, Message = message };

    [TestMethod]
    public async Task Send_BooksTransfer_AuditsAlertsAndNotifiesRecipient()
    {
        var result = await Handler().Handle(new SendSaldoCommand("anna", Dto(), "key-1"), CancellationToken.None);

        await _transfers.Received(1).Create(Arg.Is<SaldoTransfer>(t =>
            t.SenderId == "anna" && t.RecipientId == "bram" && t.Amount == 7.5m && t.Message == "Pizza" && t.RequestKey == "anna:key-1"));
        result.Amount.Should().Be(7.5m);
        result.Incoming.Should().BeFalse();
        result.RecipientName.Should().Be("Bram");
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r =>
            r.Action == AuditActions.TopUpTransferred && r.TargetUserId == "bram" && r.Amount == 7.5m), Arg.Any<CancellationToken>());
        await _alerts.Received(1).SaldoTransferredAsync("Anna S", "Bram", 7.5m, Arg.Any<CancellationToken>());
        await _notifier.Received(1).NotifyAsync("bram", "Saldo ontvangen", "Anna S heeft je € 7,50 gestuurd: Pizza",
            SendSaldoHandler.Link, true, NotificationType.SaldoTransfers);
    }

    [TestMethod]
    public async Task Send_WithoutMessageOrKey_StoresNulls()
    {
        await Handler().Handle(new SendSaldoCommand("anna", Dto(message: "  ")), CancellationToken.None);

        await _transfers.Received(1).Create(Arg.Is<SaldoTransfer>(t => t.Message == null && t.RequestKey == null));
        await _notifier.Received(1).NotifyAsync("bram", Arg.Any<string>(), "Anna S heeft je € 7,50 gestuurd.",
            Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
    }

    [TestMethod]
    public async Task Send_TooLongIdempotencyKey_Throws()
    {
        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto(), new string('k', 101)), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(SendSaldoHandler.KeyTooLongMessage);
        await _transfers.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task Send_ToYourself_Throws()
    {
        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto(recipient: "anna")), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(SendSaldoHandler.SelfMessage);
        await _transfers.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task Send_ToNonMember_Throws()
    {
        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto(recipient: "kiosk")), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(SendSaldoHandler.RecipientNotAllowedMessage);
        await _transfers.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task Send_FromNonMember_Throws403()
    {
        var act = () => Handler().Handle(new SendSaldoCommand("guest", Dto()), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        await _transfers.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(1.005)]
    [DataRow(1000.01)]
    public async Task Send_InvalidAmount_Throws(double amount)
    {
        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto(amount: (decimal)amount)), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
        await _transfers.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task Send_InsufficientSaldo_PassesTheConflictOn_WithoutSideEffects()
    {
        _transfers.Create(Arg.Any<SaldoTransfer>()).ThrowsAsync(new ConflictException("Onvoldoende"));

        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto()), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _audit.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task Send_RetriedKey_ReturnsEarlierTransfer_WithoutAuditOrNotification()
    {
        var earlier = new SaldoTransfer { SenderId = "anna", Sender = _anna, RecipientId = "bram", Recipient = _bram, Amount = 7.5m, Message = "Pizza" };
        _transfers.Create(Arg.Any<SaldoTransfer>()).Returns(earlier);

        var result = await Handler().Handle(new SendSaldoCommand("anna", Dto(), "key-1"), CancellationToken.None);

        result.Id.Should().Be(earlier.Id);
        await _audit.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task Send_KeyReusedForAnotherTransfer_Throws409()
    {
        _transfers.Create(Arg.Any<SaldoTransfer>())
            .Returns(new SaldoTransfer { SenderId = "anna", RecipientId = "bram", Amount = 1m });

        var act = () => Handler().Handle(new SendSaldoCommand("anna", Dto(), "key-1"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>().WithMessage(SendSaldoHandler.KeyReusedMessage);
    }

    [TestMethod]
    public async Task Send_NotificationFails_StillSucceeds()
    {
        _notifier.NotifyAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("push down")));

        var result = await Handler().Handle(new SendSaldoCommand("anna", Dto()), CancellationToken.None);

        result.Amount.Should().Be(7.5m);
    }

    [TestMethod]
    public async Task Recipients_AreMembersButNotYourself_ByName()
    {
        var sut = new GetSaldoTransferRecipientsHandler(_users);

        var result = await sut.Handle(new GetSaldoTransferRecipientsQuery("anna"), CancellationToken.None);

        result.Select(r => r.Id).Should().Equal("bram");
    }

    [TestMethod]
    public async Task Personal_MarksIncoming_AndClampsTake()
    {
        _transfers.GetPersonal("bram", 0, GetPersonalSaldoTransfersHandler.MaxTake).Returns(
        [
            new SaldoTransfer { SenderId = "anna", Sender = _anna, RecipientId = "bram", Recipient = _bram, Amount = 2m },
            new SaldoTransfer { SenderId = "bram", Sender = _bram, RecipientId = "anna", Recipient = _anna, Amount = 1m }
        ]);
        _transfers.GetPersonalCount("bram").Returns(2);
        var sut = new GetPersonalSaldoTransfersHandler(_transfers);

        var result = await sut.Handle(new GetPersonalSaldoTransfersQuery("bram", -5, 1000), CancellationToken.None);

        result.TotalCount.Should().Be(2);
        result.Items.Select(i => (i.Incoming, i.SenderName)).Should().Equal((true, "Anna S"), (false, "Bram"));
    }
}
