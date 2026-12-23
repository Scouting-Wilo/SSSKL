using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class InviteAndBirthdayRepositoryTests : RepositoryTest
{
    private static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private InviteLinkRepository _links = null!;
    private ApplicationUserRepository _users = null!;
    private IdentityRole _user = null!;
    private IdentityRole _guest = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _options = GetOptions();
        var factory = new MockDbContextFactory(_options);
        _links = new InviteLinkRepository(factory);
        _users = new ApplicationUserRepository(factory);
        using var context = new ApplicationDbContext(_options);
        _user = new IdentityRole(Roles.User) { NormalizedName = Roles.User.ToUpperInvariant() };
        _guest = new IdentityRole(Roles.Guest) { NormalizedName = Roles.Guest.ToUpperInvariant() };
        context.Roles.AddRange(_user, _guest);
        context.SaveChanges();
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    private ApplicationUser AddMember(string name, int? month, int? day, IdentityRole role, DateTime? archivedOn = null)
    {
        using var context = new ApplicationDbContext(_options);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(), UserName = name.ToLowerInvariant(), Name = name, Surname = "X", Email = "",
            BirthdayMonth = month, BirthdayDay = day, ArchivedOn = archivedOn
        };
        context.Users.Add(user);
        context.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
        context.SaveChanges();
        return user;
    }

    [TestMethod]
    public async Task TryUse_CountsUsesUntilTheMaximum_AndNotWhenExpiredOrRevoked()
    {
        var code = new string('a', InviteLink.CodeLength);
        await _links.Add(new InviteLink { Code = code, ExpiresOn = Now.AddDays(1), MaxUses = 2, CreatedById = "a", CreatedByName = "A" });

        (await _links.TryUse(code, Now)).Should().BeTrue();
        (await _links.TryUse(code, Now)).Should().BeTrue();
        (await _links.TryUse(code, Now)).Should().BeFalse("it was used up");
        (await _links.GetByCode(code))!.UseCount.Should().Be(2);

        var expiring = new string('b', InviteLink.CodeLength);
        await _links.Add(new InviteLink { Code = expiring, ExpiresOn = Now.AddDays(1), CreatedById = "a", CreatedByName = "A" });
        (await _links.TryUse(expiring, Now.AddDays(2))).Should().BeFalse("it expired");

        var link = await _links.GetByCode(expiring);
        (await _links.Revoke(link!.Id, Now)).Should().BeTrue();
        (await _links.TryUse(expiring, Now)).Should().BeFalse("it was revoked");
        (await _links.Revoke(Guid.NewGuid(), Now)).Should().BeFalse();
    }

    [TestMethod]
    public async Task GetRecent_NewestFirst()
    {
        await _links.Add(new InviteLink { Code = new string('a', 32), ExpiresOn = Now, CreatedOn = Now.AddDays(-2), CreatedById = "a", CreatedByName = "A" });
        await _links.Add(new InviteLink { Code = new string('b', 32), ExpiresOn = Now, CreatedOn = Now, CreatedById = "a", CreatedByName = "A" });

        (await _links.GetRecent(10)).Select(l => l.Code[0]).Should().Equal('b', 'a');
    }

    [TestMethod]
    public async Task GetWithBirthday_OnlyMembersOnThoseDays()
    {
        var sanne = AddMember("Sanne", 2, 29, _user);
        var bram = AddMember("Bram", 2, 28, _user);
        AddMember("Pending", 2, 28, _guest);
        AddMember("Archived", 2, 28, _user, archivedOn: Now);
        AddMember("Other", 3, 1, _user);

        var found = await _users.GetWithBirthday([(2, 28), (2, 29)]);

        found.Select(u => u.Id).Should().Equal(bram.Id, sanne.Id);
        (await _users.GetAllWithBirthday()).Should().HaveCount(3);
    }

    [TestMethod]
    public async Task SetBirthday_StoresAndClears_AndArchiveClearsIt()
    {
        var member = AddMember("Lotte", null, null, _user);

        await _users.SetBirthday(member.Id, 5, 17);
        (await _users.GetById(member.Id)).BirthdayDay.Should().Be(17);
        await _users.SetBirthday(member.Id, null, null);
        (await _users.GetById(member.Id)).BirthdayMonth.Should().BeNull();

        await _users.SetBirthday(member.Id, 5, 17);
        await _users.Archive(member.Id, "oud-lid-1", Now);
        (await _users.GetById(member.Id)).BirthdayMonth.Should().BeNull();
    }
}
