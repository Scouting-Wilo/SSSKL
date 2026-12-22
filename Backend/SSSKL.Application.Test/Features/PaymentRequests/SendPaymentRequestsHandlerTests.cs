using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.PaymentRequests.Commands.SendPaymentRequests;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.PaymentRequests;

[TestClass]
public class SendPaymentRequestsHandlerTests
{
    public TestContext TestContext { get; set; } = null!;

    private IApplicationUserRepository _users = null!;
    private IWhatsAppSender _whatsApp = null!;
    private IAuditLog _audit = null!;
    private readonly ApplicationUser _anna = new() { Id = "anna", UserName = "anna", Name = "Anna", Saldo = -12.5m, PhoneNumber = "06 12345678" };
    private readonly ApplicationUser _bram = new() { Id = "bram", UserName = "bram", Name = "Bram", Saldo = -2m, PhoneNumber = "kantoor" };

    [TestInitialize]
    public void Setup()
    {
        _users = Substitute.For<IApplicationUserRepository>();
        _whatsApp = Substitute.For<IWhatsAppSender>();
        _audit = Substitute.For<IAuditLog>();
        _whatsApp.IsConfigured.Returns(true);
        _whatsApp.SendPaymentRequestAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(WhatsAppSendResult.Sent("wamid.1"));
        _users.GetConsumerIds().Returns(["anna", "bram"]);
        _users.GetByIds(Arg.Any<IEnumerable<string>>())
            .Returns(ci => new[] { _anna, _bram }.Where(u => ci.Arg<IEnumerable<string>>().Contains(u.Id)).ToList());
    }

    private SendPaymentRequestsHandler Handler() => new(_users, _whatsApp, _audit);

    private ValueTask<PaymentRequestResultDto> Send(decimal? amount = null, params string[] ids) =>
        Handler().Handle(new SendPaymentRequestsCommand(new PaymentRequestCreateDto { UserIds = ids, Amount = amount }), TestContext.CancellationToken);

    [TestMethod]
    public async Task Handle_SendsToTheNormalizedNumber_WithFirstNameAmountAndSaldo_AndAudits()
    {
        var result = await Send(null, "anna");

        result.SentCount.Should().Be(1);
        await _whatsApp.Received(1).SendPaymentRequestAsync("+31612345678",
            Arg.Is<IReadOnlyList<string>>(p => p.Count == 3 && p[0] == "Anna" && p[1].Contains("12,50") && p[2].Contains("-12,50")),
            Arg.Any<CancellationToken>());
        await _audit.Received(1).RecordAsync(
            Arg.Is<AuditRecord>(r => r.Action == AuditActions.TopUpPaymentRequested && r.TargetUserId == "anna"),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Handle_InvalidStoredNumber_IsReported_NotSent()
    {
        var result = await Send(null, "bram");

        result.FailedCount.Should().Be(1);
        result.Results.Single().Error.Should().Be(SendPaymentRequestsHandler.InvalidPhoneNumberError);
        await _whatsApp.DidNotReceiveWithAnyArgs().SendPaymentRequestAsync(default!, default!, default);
    }

    [TestMethod]
    public async Task Handle_WhenWhatsAppRefuses_ReportsItsReason_AndDoesNotAudit()
    {
        _whatsApp.SendPaymentRequestAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(WhatsAppSendResult.Failed("Dit nummer is niet bereikbaar via WhatsApp."));

        var result = await Send(null, "anna");

        result.Results.Single().Error.Should().Be("Dit nummer is niet bereikbaar via WhatsApp.");
        await _audit.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [TestMethod]
    public async Task Handle_WhenNotConfigured_Throws409()
    {
        _whatsApp.IsConfigured.Returns(false);

        var act = async () => await Send(null, "anna");

        await act.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(1000.01)]
    [DataRow(1.005)]
    public async Task Handle_InvalidAmount_Throws400(double amount)
    {
        var act = async () => await Send((decimal)amount, "anna");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Handle_NoMembers_Throws400()
    {
        var act = async () => await Send(null);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Handle_MemberWhoDoesNotOrder_Throws400()
    {
        var act = async () => await Send(null, "kiosk");

        await act.Should().ThrowAsync<ArgumentException>();
    }
}
