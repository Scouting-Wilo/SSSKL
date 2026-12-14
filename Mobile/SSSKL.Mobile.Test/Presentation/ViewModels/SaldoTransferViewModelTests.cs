using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class SaldoTransferViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IHaptics _haptics = Substitute.For<IHaptics>();
    private CurrentUserService _currentUser = null!;
    private static readonly SaldoTransferRecipient Bram = new() { Id = "b", FullName = "Bram" };

    [TestInitialize]
    public void Setup()
    {
        _currentUser = new CurrentUserService(_api);
        SetSaldo(12.5m);
        _api.GetSaldoTransfersAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new Page<SaldoTransferItem>
        {
            Items =
            [
                new SaldoTransferItem { Id = Guid.NewGuid(), Amount = 3m, SenderName = "Anna", Incoming = true, Message = " Pizza ", CreatedOn = new DateTime(2026, 12, 1, 12, 0, 0) },
                new SaldoTransferItem { Id = Guid.NewGuid(), Amount = 2m, RecipientName = "Bram", Incoming = false, CreatedOn = new DateTime(2026, 11, 1, 12, 0, 0) }
            ],
            TotalCount = 2
        });
        _api.GetSaldoTransferRecipientsAsync(Arg.Any<CancellationToken>()).Returns([new SaldoTransferRecipient { Id = "a", FullName = "Anna" }, Bram]);
        _api.SendSaldoAsync(Arg.Any<SaldoTransferCreate>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => new SaldoTransferItem { Id = Guid.NewGuid(), Amount = ci.Arg<SaldoTransferCreate>().Amount, RecipientName = "Bram" });
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
    }

    private void SetSaldo(decimal saldo, bool readOnly = false) =>
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Saldo = saldo, ReadOnly = readOnly });

    private SaldoTransferViewModel Sut() => new(_api, _currentUser, _dialogs, _haptics, NullLogger<SaldoTransferViewModel>.Instance);

    private async Task<SaldoTransferViewModel> LoadedAsync(string? to = null)
    {
        var sut = Sut();
        sut.Initialize(to);
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    [DataTestMethod]
    [DataRow("2,50", "2.50")]
    [DataRow("2.5", "2.5")]
    [DataRow("€ 10", "10")]
    [DataRow(" 0,01 ", "0.01")]
    public void ParseAmount_ReadsDutchAndPlainAmounts(string text, string expected) =>
        SaldoTransferViewModel.ParseAmount(text).Should().Be(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));

    [DataTestMethod]
    [DataRow("")]
    [DataRow("abc")]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("1,005")]
    [DataRow("1.000,50")]
    public void ParseAmount_RefusesInvalid(string text) => SaldoTransferViewModel.ParseAmount(text).Should().BeNull();

    [TestMethod]
    public async Task Load_ShowsSaldoHistoryAndRecipients_AndPicksTheRecipientFromTheRoute()
    {
        var sut = await LoadedAsync(to: "b");

        sut.Saldo.Should().Be(Display.Money(12.5m));
        sut.CanTransfer.Should().BeTrue();
        sut.MaxText.Should().Be(string.Format(Texts.SaldoTransferMaxFormat, Display.Money(12.5m)));
        sut.Items.Select(i => (i.Title, i.Note, i.Incoming)).Should().Equal(("Van Anna", "Pizza", true), ("Naar Bram", null, false));
        sut.Items[0].AmountText.Should().StartWith("+");
        sut.Recipients.Should().HaveCount(2);
        sut.SelectedRecipient.Should().Be(Bram);
    }

    [TestMethod]
    public async Task Load_NoSaldo_HidesTheForm()
    {
        SetSaldo(-2m);
        var sut = await LoadedAsync();

        sut.CanTransfer.Should().BeFalse();
        sut.NoSaldo.Should().BeTrue();
    }

    [TestMethod]
    public async Task Load_ReviewAccount_HidesTheForm()
    {
        SetSaldo(10m, readOnly: true);
        var sut = await LoadedAsync();

        sut.CanTransfer.Should().BeFalse();
        sut.NoSaldo.Should().BeFalse();
        sut.IsReadOnly.Should().BeTrue();
    }

    [TestMethod]
    public async Task Send_ConfirmsThenSends_AndResetsTheForm()
    {
        var sut = await LoadedAsync(to: "b");
        sut.AmountText = "5,00";
        sut.Message = " Bedankt ";
        SetSaldo(7.5m);

        await sut.SendCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ConfirmAsync(Texts.SaldoTransferConfirmTitle,
            string.Format(Texts.SaldoTransferConfirmFormat, Display.Money(5m), "Bram", Display.Money(7.5m)), Texts.SaldoTransferSend, Texts.Cancel);
        await _api.Received(1).SendSaldoAsync(Arg.Is<SaldoTransferCreate>(t => t.RecipientId == "b" && t.Amount == 5m && t.Message == "Bedankt"),
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        _haptics.Received(1).Success();
        sut.Items.Should().HaveCount(3);
        sut.AmountText.Should().BeEmpty();
        sut.SelectedRecipient.Should().BeNull();
        sut.Saldo.Should().Be(Display.Money(7.5m));
    }

    [TestMethod]
    public async Task Send_Cancelled_SendsNothing()
    {
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false);
        var sut = await LoadedAsync(to: "b");
        sut.AmountText = "5";

        await sut.SendCommand.ExecuteAsync(null);

        await _api.DidNotReceiveWithAnyArgs().SendSaldoAsync(default!, default!, default);
    }

    [TestMethod]
    public async Task Send_MoreThanTheSaldoOrInvalid_AlertsWithoutSending()
    {
        var sut = await LoadedAsync(to: "b");

        sut.AmountText = "12,51";
        await sut.SendCommand.ExecuteAsync(null);
        sut.AmountText = "twee";
        await sut.SendCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.SaldoTransferTooMuch);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.SaldoTransferInvalidAmount);
        await _api.DidNotReceiveWithAnyArgs().SendSaldoAsync(default!, default!, default);
    }

    [TestMethod]
    public async Task Send_NoAnswer_RetryUsesTheSameKey()
    {
        var keys = new List<string>();
        _api.SendSaldoAsync(Arg.Any<SaldoTransferCreate>(), Arg.Do<string>(keys.Add), Arg.Any<CancellationToken>())
            .Returns(_ => throw new HttpRequestException("offline"), _ => new SaldoTransferItem { Id = Guid.NewGuid(), Amount = 5m });
        var sut = await LoadedAsync(to: "b");
        sut.AmountText = "5";

        await sut.SendCommand.ExecuteAsync(null);
        await sut.SendCommand.ExecuteAsync(null);

        keys.Should().HaveCount(2);
        keys[1].Should().Be(keys[0]);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.SaldoTransferFailed);
    }

    [TestMethod]
    public async Task Send_Refused_ShowsTheApiMessage_AndNextAttemptGetsANewKey()
    {
        var keys = new List<string>();
        _api.SendSaldoAsync(Arg.Any<SaldoTransferCreate>(), Arg.Do<string>(keys.Add), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.Conflict, "Je saldo is niet hoog genoeg voor dit bedrag."));
        var sut = await LoadedAsync(to: "b");
        sut.AmountText = "5";

        await sut.SendCommand.ExecuteAsync(null);
        await sut.SendCommand.ExecuteAsync(null);

        await _dialogs.Received(2).AlertAsync(Texts.Error, "Je saldo is niet hoog genoeg voor dit bedrag.");
        keys.Should().HaveCount(2).And.OnlyHaveUniqueItems();
        _haptics.Received(2).Error();
    }
}
