using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class GiftDrawRepositoryTests : RepositoryTest
{
    private static readonly DateTime Now = new(2026, 11, 20, 19, 0, 0, DateTimeKind.Utc);
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private GiftDrawRepository _repository = null!;
    private ApplicationUser _anna = null!;
    private ApplicationUser _bert = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _options = GetOptions();
        _repository = new GiftDrawRepository(new MockDbContextFactory(_options));
        _anna = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "anna", Name = "Anna", Surname = "V", Email = "" };
        _bert = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "bert", Name = "Bert", Surname = "W", Email = "" };
        using var context = new ApplicationDbContext(_options);
        context.Users.AddRange(_anna, _bert);
        context.SaveChanges();
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    private async Task<GiftDraw> AddDraw(bool creatorJoins = true)
    {
        var draw = new GiftDraw { Name = "Sinterklaas", CreatedById = TestUser.Id, Budget = 15m, ExchangeOn = new DateOnly(2026, 12, 5) };
        await _repository.Add(draw, creatorJoins);
        return draw;
    }

    private Dictionary<string, string> Circle() => new()
    {
        [TestUser.Id] = _anna.Id,
        [_anna.Id] = _bert.Id,
        [_bert.Id] = TestUser.Id,
    };

    [TestMethod]
    public async Task Add_WithTheCreatorAsParticipant_AndLoadsNames()
    {
        var draw = await AddDraw();
        await _repository.AddParticipant(draw.Id, _anna.Id);

        var loaded = await _repository.GetById(draw.Id);

        loaded!.Draw.CreatedBy!.Id.Should().Be(TestUser.Id);
        loaded.Draw.ExchangeOn.Should().Be(new DateOnly(2026, 12, 5));
        loaded.Participants.Select(p => p.UserId).Should().BeEquivalentTo([TestUser.Id, _anna.Id]);
        loaded.Participants.Should().OnlyContain(p => p.User != null);
        (await _repository.GetAll(10)).Should().ContainSingle(d => d.Draw.Id == draw.Id && d.Participants.Count == 2);
    }

    [TestMethod]
    public async Task AddParticipant_FalseWhenAlreadyIn()
    {
        var draw = await AddDraw();

        (await _repository.AddParticipant(draw.Id, TestUser.Id)).Should().BeFalse();
        (await _repository.AddParticipant(draw.Id, _anna.Id)).Should().BeTrue();
    }

    [TestMethod]
    public async Task SaveDraw_StoresTheLotsOnce()
    {
        var draw = await AddDraw();
        await _repository.AddParticipant(draw.Id, _anna.Id);
        await _repository.AddParticipant(draw.Id, _bert.Id);

        (await _repository.SaveDraw(draw.Id, Circle(), Now)).Should().BeTrue();
        (await _repository.SaveDraw(draw.Id, Circle(), Now)).Should().BeFalse();

        var loaded = await _repository.GetById(draw.Id);
        loaded!.Draw.DrawnOn.Should().Be(Now);
        loaded.Participants.Single(p => p.UserId == _anna.Id).RecipientId.Should().Be(_bert.Id);
    }

    [TestMethod]
    public async Task SaveDraw_RefusesWhenTheParticipantsChanged()
    {
        var draw = await AddDraw();
        await _repository.AddParticipant(draw.Id, _anna.Id);

        (await _repository.SaveDraw(draw.Id, Circle(), Now)).Should().BeFalse();

        var loaded = await _repository.GetById(draw.Id);
        loaded!.Draw.DrawnOn.Should().BeNull();
        loaded.Participants.Should().OnlyContain(p => p.RecipientId == null);
    }

    [TestMethod]
    public async Task AfterTheDraw_NobodyJoinsOrLeaves_UntilItIsReset()
    {
        var draw = await AddDraw();
        await _repository.AddParticipant(draw.Id, _anna.Id);
        await _repository.AddParticipant(draw.Id, _bert.Id);
        await _repository.SaveDraw(draw.Id, Circle(), Now);
        var late = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "cor", Name = "Cor", Email = "" };
        await using (var context = new ApplicationDbContext(_options))
        {
            context.Users.Add(late);
            await context.SaveChangesAsync();
        }

        await FluentActions.Awaiting(() => _repository.AddParticipant(draw.Id, late.Id)).Should().ThrowAsync<ConflictException>();
        (await _repository.RemoveParticipant(draw.Id, _anna.Id)).Should().BeFalse();

        await _repository.ResetDraw(draw.Id);
        var reset = await _repository.GetById(draw.Id);
        reset!.Draw.DrawnOn.Should().BeNull();
        reset.Participants.Should().HaveCount(3).And.OnlyContain(p => p.RecipientId == null);
        (await _repository.RemoveParticipant(draw.Id, _anna.Id)).Should().BeTrue();
    }

    [TestMethod]
    public async Task UpdateWishlistAndDelete()
    {
        var draw = await AddDraw();
        await _repository.SetWishlist(draw.Id, TestUser.Id, "Sokken");
        await _repository.Update(draw.Id, "Kerst", "Bij Anna", null, null);

        var loaded = await _repository.GetById(draw.Id);
        loaded!.Draw.Name.Should().Be("Kerst");
        loaded.Draw.Budget.Should().BeNull();
        loaded.Participants.Single().Wishlist.Should().Be("Sokken");

        await _repository.Delete(draw.Id);
        (await _repository.GetById(draw.Id)).Should().BeNull();
    }
}
