using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

/// <summary>The site search's repository methods (case-insensitive contains on SQLite, visibility, order, limit).</summary>
[TestClass]
public class SearchRepositoryTests : RepositoryTest
{
    private ApplicationDbContext _context = null!;
    private MockDbContextFactory _factory = null!;
    private IdentityRole _leiding = null!;
    private IdentityRole _user = null!;
    private IdentityRole _kiosk = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _context = new ApplicationDbContext(GetOptions());
        _factory = new MockDbContextFactory(GetOptions());

        _leiding = new IdentityRole("Leiding") { NormalizedName = "LEIDING" };
        _user = new IdentityRole(Roles.User) { NormalizedName = "USER" };
        _kiosk = new IdentityRole(Roles.Kiosk) { NormalizedName = "KIOSK" };
        _context.Roles.AddRange(_leiding, _user, _kiosk);
        _context.SaveChanges();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _context.Dispose();
        CleanupDatabase();
    }

    private ApplicationUser AddUser(string userName, string name, string surname, IdentityRole role)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = userName, Name = name, Surname = surname, Email = "" };
        _context.Users.Add(user);
        _context.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
        _context.SaveChanges();
        return user;
    }

    [TestMethod]
    public async Task Users_MatchNameSurnameOrUserNameCaseInsensitive_OnlyActiveMembers()
    {
        AddUser("pietje", "Piet", "Klaassen", _user);
        AddUser("kp", "Karel", "Pieters", _user);
        AddUser("xyz", "Anna", "Bos", _user);
        AddUser("kassa-piet", "Kassa", "Piet", _kiosk);
        var repository = new ApplicationUserRepository(_factory);

        var result = await repository.Search("PIET", 5);

        result.Select(u => u.Name).Should().Equal("Karel", "Piet");
        (await repository.Search("pietj", 5)).Should().ContainSingle().Which.UserName.Should().Be("pietje");
        (await repository.Search("piet", 1)).Should().HaveCount(1);
    }

    [TestMethod]
    public async Task Events_MatchTitleOrPlace_UpcomingFirst_AndRespectRoles()
    {
        var now = DateTime.UtcNow;
        Event NewEvent(string title, int startDays, string? place = null, bool restricted = false)
        {
            var e = new Event
            {
                Id = Guid.NewGuid(), Title = title, Description = "", CreatorId = TestUser.Id,
                StartDateTime = now.AddDays(startDays), EndDateTime = now.AddDays(startDays).AddHours(2), LocationName = place
            };
            if (restricted) e.RequiredRoles.Add(_leiding);
            return e;
        }
        _context.Event.AddRange(
            NewEvent("Oud kampvuur", -30),
            NewEvent("Recent Kampvuur", -2),
            NewEvent("Later kampvuur", 20),
            NewEvent("Volgende week", 7, place: "Kampvuurkuil"),
            NewEvent("Geheim kampvuur", 3, restricted: true),
            NewEvent("Iets anders", 1));
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        var repository = new EventRepository(_factory);

        var asMember = await repository.Search("KAMPVUUR", 10, [Roles.User], isAdmin: false);
        var asLeiding = await repository.Search("kampvuur", 10, [Roles.User, "Leiding"], isAdmin: false);
        var asAdmin = await repository.Search("kampvuur", 2, null, isAdmin: true);

        asMember.Select(e => e.Title).Should().Equal("Volgende week", "Later kampvuur", "Recent Kampvuur", "Oud kampvuur");
        asLeiding.Select(e => e.Title).Should().Contain("Geheim kampvuur").And.HaveCount(5);
        asAdmin.Select(e => e.Title).Should().Equal("Geheim kampvuur", "Volgende week");
    }

    [TestMethod]
    public async Task Quotes_MatchTextCaseInsensitive_NewestFirst_AndRespectRoles()
    {
        Quote NewQuote(string text, int year, bool restricted = false)
        {
            var q = new Quote { Text = text, DateSaid = new DateTime(year, 1, 1), CreatedById = TestUser.Id };
            if (restricted) q.VisibleToRoles.Add(_leiding);
            return q;
        }
        _context.Quote.AddRange(
            NewQuote("Wie heeft mijn Bier gepakt?", 2024),
            NewQuote("Nog een bier graag", 2025),
            NewQuote("Geheim bier", 2026, restricted: true),
            NewQuote("Thee", 2026));
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        var repository = new QuoteRepository(_context);

        var asMember = await repository.Search("BIER", 10, [Roles.User], isAdmin: false);
        var asLeiding = await repository.Search("bier", 10, ["Leiding"], isAdmin: false);
        var asAdmin = await repository.Search("bier", 1, null, isAdmin: true);

        asMember.Select(q => q.Text).Should().Equal("Nog een bier graag", "Wie heeft mijn Bier gepakt?");
        asLeiding.Should().HaveCount(3);
        asAdmin.Should().ContainSingle().Which.Text.Should().Be("Geheim bier");
    }

    [TestMethod]
    public async Task Products_MatchNameCaseInsensitive_ByName_AvailableOnlyForMembers()
    {
        _context.Product.AddRange(
            new Product { Name = "Cola", Price = 1m, Stock = 10 },
            new Product { Name = "Cola Zero", Price = 1m, Stock = 0 },
            new Product { Name = "Coca Cola Light", Price = 1m, Stock = 0, TrackStock = false },
            new Product { Name = "Fanta", Price = 1m, Stock = 10 });
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        var repository = new ProductRepository(_factory);

        var available = await repository.Search("cOLa", 10, availableOnly: true);
        var all = await repository.Search("cola", 10, availableOnly: false);

        available.Select(p => p.Name).Should().Equal("Coca Cola Light", "Cola");
        all.Select(p => p.Name).Should().Equal("Coca Cola Light", "Cola", "Cola Zero");
    }
}
