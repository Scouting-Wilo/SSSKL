using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class SaldoTransferRepositoryTests : RepositoryTest
{
    private SaldoTransferRepository _sut = null!;
    private ApplicationUser _recipient = null!;

    [TestInitialize]
    public async Task TestInitialize()
    {
        InitializeDatabase();
        _sut = new SaldoTransferRepository(new MockDbContextFactory(GetOptions()));
        _recipient = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "recipient", Name = "Ria", Email = "" };
        await using var context = new ApplicationDbContext(GetOptions());
        context.Users.Add(_recipient);
        await context.SaveChangesAsync();
        await SetSaldo(TestUser.Id, 10m);
        await SetSaldo(_recipient.Id, 2m);
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    private async Task SetSaldo(string userId, decimal saldo)
    {
        await using var context = new ApplicationDbContext(GetOptions());
        await context.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Saldo, saldo));
    }

    private async Task<decimal> Saldo(string userId)
    {
        await using var context = new ApplicationDbContext(GetOptions());
        return await context.Users.Where(u => u.Id == userId).Select(u => u.Saldo).SingleAsync();
    }

    private async Task<int> TransferCount()
    {
        await using var context = new ApplicationDbContext(GetOptions());
        return await context.SaldoTransfer.CountAsync();
    }

    private SaldoTransfer Transfer(decimal amount, string? key = null) =>
        new() { SenderId = TestUser.Id, RecipientId = _recipient.Id, Amount = amount, Message = "Bedankt", RequestKey = key };

    [TestMethod]
    public async Task Create_MovesTheMoneyAndStoresTheTransfer()
    {
        var created = await _sut.Create(Transfer(4m));

        (await Saldo(TestUser.Id)).Should().Be(6m);
        (await Saldo(_recipient.Id)).Should().Be(6m);
        (await TransferCount()).Should().Be(1);
        created.Amount.Should().Be(4m);
    }

    [TestMethod]
    public async Task Create_TheWholeSaldo_LeavesZero()
    {
        await _sut.Create(Transfer(10m));

        (await Saldo(TestUser.Id)).Should().Be(0m);
        (await Saldo(_recipient.Id)).Should().Be(12m);
    }

    [TestMethod]
    public async Task Create_MoreThanTheSaldo_ThrowsAndRollsBack()
    {
        var act = () => _sut.Create(Transfer(10.01m));

        await act.Should().ThrowAsync<ConflictException>().WithMessage(SaldoTransferRepository.InsufficientSaldoMessage);
        (await Saldo(TestUser.Id)).Should().Be(10m);
        (await Saldo(_recipient.Id)).Should().Be(2m);
        (await TransferCount()).Should().Be(0);
    }

    [TestMethod]
    public async Task Create_ToArchivedRecipient_ThrowsAndRollsBack()
    {
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            await context.Users.Where(u => u.Id == _recipient.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.ArchivedOn, DateTime.UtcNow));
        }

        var act = () => _sut.Create(Transfer(1m));

        await act.Should().ThrowAsync<NotFoundException>();
        (await Saldo(TestUser.Id)).Should().Be(10m);
        (await Saldo(_recipient.Id)).Should().Be(2m);
        (await TransferCount()).Should().Be(0);
    }

    [TestMethod]
    public async Task Create_ToYourselfOrNothing_Throws()
    {
        await FluentActions.Invoking(() => _sut.Create(new SaldoTransfer { SenderId = TestUser.Id, RecipientId = TestUser.Id, Amount = 1m }))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Invoking(() => _sut.Create(Transfer(0m))).Should().ThrowAsync<ArgumentException>();
        (await Saldo(TestUser.Id)).Should().Be(10m);
    }

    [TestMethod]
    public async Task Create_SameRequestKeyTwice_BooksOnce_AndReturnsTheFirst()
    {
        var first = await _sut.Create(Transfer(3m, "user:key"));
        var second = await _sut.Create(Transfer(3m, "user:key"));

        second.Id.Should().Be(first.Id);
        second.Sender.Should().NotBeNull();
        (await Saldo(TestUser.Id)).Should().Be(7m);
        (await TransferCount()).Should().Be(1);
    }

    [TestMethod]
    public async Task GetPersonal_ReturnsSentAndReceived_NewestFirst()
    {
        await _sut.Create(Transfer(1m));
        await SetSaldo(_recipient.Id, 5m);
        var back = await _sut.Create(new SaldoTransfer { SenderId = _recipient.Id, RecipientId = TestUser.Id, Amount = 2m, CreatedOn = DateTime.UtcNow.AddMinutes(1) });

        var mine = await _sut.GetPersonal(TestUser.Id, 0, 10);

        mine.Select(t => t.Id).First().Should().Be(back.Id);
        mine.Should().HaveCount(2).And.OnlyContain(t => t.Sender != null && t.Recipient != null);
        (await _sut.GetPersonalCount(TestUser.Id)).Should().Be(2);
        (await _sut.GetPersonal(TestUser.Id, 1, 10)).Should().ContainSingle();
    }
}
