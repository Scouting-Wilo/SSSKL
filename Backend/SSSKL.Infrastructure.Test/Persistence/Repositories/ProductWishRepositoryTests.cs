using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class ProductWishRepositoryTests : RepositoryTest
{
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private ProductWishRepository _repository = null!;
    private ApplicationUser _other = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _options = GetOptions();
        _repository = new ProductWishRepository(new MockDbContextFactory(_options));
        _other = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "anna", Name = "Anna", Surname = "V", Email = "" };
        using var context = new ApplicationDbContext(_options);
        context.Users.Add(_other);
        context.SaveChanges();
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    private async Task<ProductWish> AddWish(string name, string? createdBy = null, DateTime? createdOn = null)
    {
        var wish = new ProductWish { Name = name, CreatedById = createdBy ?? TestUser.Id, CreatedOn = createdOn ?? Now };
        await _repository.Add(wish);
        return wish;
    }

    [TestMethod]
    public async Task Add_CountsTheCreatorsOwnVote()
    {
        var wish = await AddWish("Fristi");

        var result = await _repository.GetById(wish.Id, TestUser.Id);

        result.Should().NotBeNull();
        result!.VoteCount.Should().Be(1);
        result.HasVoted.Should().BeTrue();
        result.Wish.CreatedBy!.UserName.Should().Be("testuser");
        (await _repository.GetById(wish.Id, _other.Id))!.HasVoted.Should().BeFalse();
        (await _repository.GetById(Guid.NewGuid(), TestUser.Id)).Should().BeNull();
    }

    [TestMethod]
    public async Task GetAll_MostVotesFirst_ThenOldest_FilteredAndLimited()
    {
        var old = await AddWish("Fristi", createdOn: Now.AddDays(-2));
        var popular = await AddWish("Chocomel", _other.Id, Now);
        await _repository.ToggleVote(popular.Id, TestUser.Id);
        var declined = await AddWish("Wodka", createdOn: Now.AddDays(-5));
        await _repository.SetStatus(declined.Id, ProductWishStatus.Declined, Now);

        var all = await _repository.GetAll(null, TestUser.Id, 10);
        var open = await _repository.GetAll(ProductWishStatus.Open, TestUser.Id, 10);
        var top = await _repository.GetAll(null, TestUser.Id, 1);

        all.Select(w => w.Wish.Name).Should().Equal("Chocomel", "Wodka", "Fristi");
        open.Select(w => w.Wish.Id).Should().Equal(popular.Id, old.Id);
        open[0].VoteCount.Should().Be(2);
        open[0].HasVoted.Should().BeTrue();
        top.Should().ContainSingle();
    }

    [TestMethod]
    public async Task FindOpenByName_IgnoresCase_AndClosedWishes()
    {
        var wish = await AddWish("Fristi");

        (await _repository.FindOpenByName("FRISTI"))!.Id.Should().Be(wish.Id);
        (await _repository.FindOpenByName("Cola")).Should().BeNull();

        await _repository.SetStatus(wish.Id, ProductWishStatus.Added, Now);
        (await _repository.FindOpenByName("fristi")).Should().BeNull();
        var stored = await _repository.GetById(wish.Id, TestUser.Id);
        stored!.Wish.Status.Should().Be(ProductWishStatus.Added);
        stored.Wish.StatusChangedOn.Should().Be(Now);
    }

    [TestMethod]
    public async Task CountOpenCreatedBy_CountsOnlyOwnOpenWishes()
    {
        await AddWish("Fristi");
        var added = await AddWish("Cola");
        await AddWish("Chips", _other.Id);
        await _repository.SetStatus(added.Id, ProductWishStatus.Added, Now);

        (await _repository.CountOpenCreatedBy(TestUser.Id)).Should().Be(1);
    }

    [TestMethod]
    public async Task ToggleVote_AddsThenRemoves()
    {
        var wish = await AddWish("Fristi");

        (await _repository.ToggleVote(wish.Id, _other.Id)).Should().BeTrue();
        (await _repository.GetById(wish.Id, _other.Id))!.VoteCount.Should().Be(2);
        (await _repository.ToggleVote(wish.Id, _other.Id)).Should().BeFalse();
        (await _repository.GetById(wish.Id, _other.Id))!.VoteCount.Should().Be(1);
    }

    [TestMethod]
    public async Task GetInterestedUserIds_CreatorAndVotersOnce()
    {
        var wish = await AddWish("Fristi");
        await _repository.ToggleVote(wish.Id, _other.Id);

        (await _repository.GetInterestedUserIds(wish.Id)).Should().BeEquivalentTo([TestUser.Id, _other.Id]);
        (await _repository.GetInterestedUserIds(Guid.NewGuid())).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Delete_RemovesTheWishAndItsVotes()
    {
        var wish = await AddWish("Fristi");
        await _repository.ToggleVote(wish.Id, _other.Id);

        await _repository.Delete(wish.Id);

        (await _repository.GetById(wish.Id, TestUser.Id)).Should().BeNull();
        await using var context = new ApplicationDbContext(_options);
        (await context.ProductWishVote.CountAsync()).Should().Be(0);
    }
}
