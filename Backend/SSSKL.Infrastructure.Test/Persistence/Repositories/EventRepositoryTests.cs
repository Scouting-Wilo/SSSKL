using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class EventRepositoryTests : RepositoryTest
{
    public TestContext TestContext { get; set; } = null!;

    private ApplicationDbContext _context = null!;
    private EventRepository _repository = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        var options = GetOptions();
        _context = new ApplicationDbContext(options);
        _repository = new EventRepository(new MockDbContextFactory(options));
    }

    [TestCleanup]
    public void Cleanup()
    {
        CleanupDatabase();
    }

    [TestMethod]
    public async Task GetAll_OrdersFutureASC_AndPastDESC()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var creator = new ApplicationUser 
        { 
            Id = Guid.NewGuid().ToString(), 
            UserName = "test@example.com",
            Email = "test@example.com",
            Name = "Test",
            Surname = "User",
            Saldo = 0
        };
        await _context.Users.AddAsync(creator, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        var pastEventEarly = new Event 
        { 
            Id = Guid.NewGuid(), 
            Title = "Past Early", 
            Description = "Desc",
            CreatorId = creator.Id,
            Creator = creator,
            StartDateTime = now.AddDays(-10), 
            EndDateTime = now.AddDays(-9),
            CreatedOn = now.AddDays(-11)
        };
        var pastEventLate = new Event 
        { 
            Id = Guid.NewGuid(), 
            Title = "Past Late", 
            Description = "Desc",
            CreatorId = creator.Id,
            Creator = creator,
            StartDateTime = now.AddDays(-5), 
            EndDateTime = now.AddDays(-4),
            CreatedOn = now.AddDays(-6)
        };
        var futureEventEarly = new Event 
        { 
            Id = Guid.NewGuid(), 
            Title = "Future Early", 
            Description = "Desc",
            CreatorId = creator.Id,
            Creator = creator,
            StartDateTime = now.AddDays(5), 
            EndDateTime = now.AddDays(6),
            CreatedOn = now.AddDays(-1)
        };
        var futureEventLate = new Event 
        { 
            Id = Guid.NewGuid(), 
            Title = "Future Late", 
            Description = "Desc",
            CreatorId = creator.Id,
            Creator = creator,
            StartDateTime = now.AddDays(10), 
            EndDateTime = now.AddDays(11),
            CreatedOn = now.AddDays(-1)
        };

        await _context.Event.AddRangeAsync(pastEventLate, futureEventLate, pastEventEarly, futureEventEarly);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        // Act
        var result = await _repository.GetAll(0, 10, false);

        // Assert
        result.Should().HaveCount(4, "all events should be returned when futureOnly is false");
        result[0].Title.Should().Be("Future Early");
        result[1].Title.Should().Be("Future Late");
        result[2].Title.Should().Be("Past Late"); // Most recent past first
        result[3].Title.Should().Be("Past Early"); // Older past last
    }

    [TestMethod]
    public async Task GetById_WithExistingId_ReturnsEvent()
    {
        // Arrange
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "Desc", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1), CreatorId = TestUser.Id };
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        // Act
        var result = await _repository.GetById(e.Id);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(e.Id);
    }

    [TestMethod]
    public async Task GetById_WithNonExistentId_ReturnsNull()
    {
        // Act
        var result = await _repository.GetById(Guid.NewGuid());

        // Assert
        result.Should().BeNull();
    }

    [TestMethod]
    public async Task Add_AddsEventToDb()
    {
        // Arrange
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "Desc", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1), CreatorId = TestUser.Id };

        // Act
        await _repository.Add(e);

        // Assert
        (await _context.Event.FindAsync([e.Id], TestContext.CancellationToken)).Should().NotBeNull();
    }

    [TestMethod]
    public async Task Update_UpdatesEventInDb()
    {
        // Arrange
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "Desc", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1), CreatorId = TestUser.Id };
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        e.Title = "Updated";

        // Act
        await _repository.Update(e);

        // Assert
        var updated = await _context.Event.FindAsync([e.Id], TestContext.CancellationToken);
        updated!.Title.Should().Be("Updated");
    }

    [TestMethod]
    public async Task Update_StoresDeadlineAndCapacity()
    {
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "Desc", StartDateTime = DateTime.UtcNow, EndDateTime = DateTime.UtcNow.AddHours(1), CreatorId = TestUser.Id };
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        var deadline = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        await _repository.Update(new Event { Id = e.Id, Title = "Test", Description = "Desc", StartDateTime = e.StartDateTime, EndDateTime = e.EndDateTime, CreatorId = TestUser.Id, ResponseDeadline = deadline, MaxAttendees = 12 });

        var loaded = await _repository.GetById(e.Id);
        loaded!.ResponseDeadline.Should().Be(deadline);
        loaded.ResponseDeadline!.Value.Kind.Should().Be(DateTimeKind.Utc);
        loaded.MaxAttendees.Should().Be(12);
    }

    [TestMethod]
    public async Task GetForCalendar_ReturnsVisibleEventsEndingAfterTheDate_WithResponses()
    {
        var now = DateTime.UtcNow;
        var role = new IdentityRole("Leiding") { NormalizedName = "LEIDING" };
        await _context.Roles.AddAsync(role, TestContext.CancellationToken);
        var old = new Event { Id = Guid.NewGuid(), Title = "Old", Description = "D", StartDateTime = now.AddDays(-60), EndDateTime = now.AddDays(-59), CreatorId = TestUser.Id };
        var soon = new Event { Id = Guid.NewGuid(), Title = "Soon", Description = "D", StartDateTime = now.AddDays(2), EndDateTime = now.AddDays(2).AddHours(2), CreatorId = TestUser.Id };
        var restricted = new Event { Id = Guid.NewGuid(), Title = "Restricted", Description = "D", StartDateTime = now.AddDays(1), EndDateTime = now.AddDays(1).AddHours(2), CreatorId = TestUser.Id, RequiredRoles = [role] };
        soon.Responses.Add(new EventResponse { EventId = soon.Id, UserId = TestUser.Id, Status = EventResponseStatus.Accepted });
        await _context.Event.AddRangeAsync([old, soon, restricted], TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        var forUser = await _repository.GetForCalendar(now.AddDays(-30), ["User"], false);
        var forLeiding = await _repository.GetForCalendar(now.AddDays(-30), ["Leiding"], false);
        var forAdmin = await _repository.GetForCalendar(now.AddDays(-30), null, true);

        forUser.Select(e => e.Title).Should().Equal("Soon");
        forUser[0].Responses.Should().ContainSingle();
        forLeiding.Select(e => e.Title).Should().Equal("Restricted", "Soon");
        forAdmin.Select(e => e.Title).Should().Equal("Restricted", "Soon");
    }

    [TestMethod]
    public async Task Update_WhenEventIsAlreadyTracked_UpdatesWithoutConcurrencyFailure()
    {
        // Arrange
        var role = new IdentityRole("Admins");
        var image = new EventImage
        {
            Id = Guid.NewGuid(),
            FileName = "before.png",
            Uri = "https://example.test/before.png",
            ContentType = "image/png",
            CreatedOn = DateTime.UtcNow
        };

        var e = new Event
        {
            Id = Guid.NewGuid(),
            Title = "Original",
            Description = "Desc",
            StartDateTime = DateTime.UtcNow,
            EndDateTime = DateTime.UtcNow.AddHours(1),
            CreatorId = TestUser.Id,
            Image = image,
            RequiredRoles = new List<IdentityRole> { role }
        };

        await _context.Roles.AddAsync(role, TestContext.CancellationToken);
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        _context.ChangeTracker.Clear();
        var tracked = await _context.Event
            .Include(x => x.Image)
            .Include(x => x.RequiredRoles)
            .SingleAsync(x => x.Id == e.Id, TestContext.CancellationToken);

        tracked.Title = "Updated";
        tracked.Description = "Updated description";
        tracked.StartDateTime = DateTime.UtcNow.AddDays(1);
        tracked.EndDateTime = DateTime.UtcNow.AddDays(1).AddHours(2);
        tracked.Image!.FileName = "after.png";
        tracked.Image.Uri = "https://example.test/after.png";
        tracked.Image.ContentType = "image/jpeg";

        // Act
        var act = () => _repository.Update(tracked);

        // Assert
        await act.Should().NotThrowAsync();
        var updated = await _context.Event
            .Include(x => x.Image)
            .Include(x => x.RequiredRoles)
            .SingleAsync(x => x.Id == e.Id, TestContext.CancellationToken);

        updated.Title.Should().Be("Updated");
        updated.Image.Should().NotBeNull();
        updated.Image!.FileName.Should().Be("after.png");
    }

    [TestMethod]
    public async Task Delete_RemovesEventFromDb()
    {
        // Arrange
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "Desc", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1), CreatorId = TestUser.Id };
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        // Act
        await _repository.Delete(e.Id);

        // Assert
        await using var verificationContext = new ApplicationDbContext(GetOptions());
        (await verificationContext.Event.FindAsync([e.Id], TestContext.CancellationToken)).Should().BeNull();
    }

    [TestMethod]
    public async Task GetCount_ReturnsCorrectCount()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var e1 = new Event { Id = Guid.NewGuid(), Title = "Future", StartDateTime = now.AddDays(1), EndDateTime = now.AddDays(2), Description = "D", CreatorId = TestUser.Id };
        var e2 = new Event { Id = Guid.NewGuid(), Title = "Past", StartDateTime = now.AddDays(-2), EndDateTime = now.AddDays(-1), Description = "D", CreatorId = TestUser.Id };
        await _context.Event.AddRangeAsync(e1, e2);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        // Act & Assert
        (await _repository.GetCount(futureOnly: false)).Should().Be(2);
        (await _repository.GetCount(futureOnly: true)).Should().Be(1);
    }

    [TestMethod]
    public async Task Responses_CRUD_Operations()
    {
        // Arrange
        var e = new Event { Id = Guid.NewGuid(), Title = "Test", Description = "D", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1), CreatorId = TestUser.Id };
        var u = new ApplicationUser { Id = "user2", UserName = "u2", Email = "u2@e.com", Name = "N", Surname = "S" };
        await _context.Event.AddAsync(e, TestContext.CancellationToken);
        await _context.Users.AddAsync(u, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        var response = new EventResponse { EventId = e.Id, UserId = u.Id, Status = EventResponseStatus.Accepted, CreatedOn = DateTime.Now };

        // Act: Add
        await _repository.AddResponse(response);
        (await _repository.GetResponse(e.Id, u.Id)).Should().NotBeNull();

        // Act: Update
        response.Status = EventResponseStatus.Declined;
        await _repository.UpdateResponse(response);
        (await _repository.GetResponse(e.Id, u.Id))!.Status.Should().Be(EventResponseStatus.Declined);

        // Act: Delete
        await _repository.DeleteResponse(response);
        (await _repository.GetResponse(e.Id, u.Id)).Should().BeNull();
    }

    private async Task<ApplicationUser> AddUser(string name)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"{name}@example.com",
            Email = $"{name}@example.com",
            Name = name
        };
        await _context.Users.AddAsync(user, TestContext.CancellationToken);
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        return user;
    }

    private static Event NewEvent(string creatorId) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Kamp",
        Description = "Desc",
        CreatorId = creatorId,
        StartDateTime = DateTime.UtcNow.AddDays(1),
        EndDateTime = DateTime.UtcNow.AddDays(2)
    };

    [TestMethod]
    public async Task Add_WithOrganisers_GetByIdLoadsThemWithUsers()
    {
        var creator = await AddUser("creator");
        var co = await AddUser("co");
        var e = NewEvent(creator.Id);
        e.Organisers.Add(new EventOrganiser { EventId = e.Id, UserId = co.Id });

        await _repository.Add(e);
        var loaded = await _repository.GetById(e.Id);

        loaded!.Organisers.Should().ContainSingle();
        loaded.Organisers.Single().User.Name.Should().Be("co");
        loaded.IsOrganiser(co.Id).Should().BeTrue();
        loaded.IsOrganiser(creator.Id).Should().BeTrue();
    }

    [TestMethod]
    public async Task Update_ReplacesOrganisers()
    {
        var creator = await AddUser("creator");
        var keep = await AddUser("keep");
        var drop = await AddUser("drop");
        var add = await AddUser("add");
        var e = NewEvent(creator.Id);
        e.Organisers.Add(new EventOrganiser { EventId = e.Id, UserId = keep.Id });
        e.Organisers.Add(new EventOrganiser { EventId = e.Id, UserId = drop.Id });
        await _repository.Add(e);

        var loaded = await _repository.GetById(e.Id);
        loaded!.Organisers = [new EventOrganiser { EventId = e.Id, UserId = keep.Id }, new EventOrganiser { EventId = e.Id, UserId = add.Id }];
        await _repository.Update(loaded);

        var updated = await _repository.GetById(e.Id);
        updated!.Organisers.Select(o => o.UserId).Should().BeEquivalentTo([keep.Id, add.Id]);
    }

    [TestMethod]
    public async Task Delete_RemovesOrganiserRows()
    {
        var creator = await AddUser("creator");
        var co = await AddUser("co");
        var e = NewEvent(creator.Id);
        e.Organisers.Add(new EventOrganiser { EventId = e.Id, UserId = co.Id });
        await _repository.Add(e);

        await _repository.Delete(e.Id);

        await using var context = new ApplicationDbContext(GetOptions());
        (await context.EventOrganiser.CountAsync(TestContext.CancellationToken)).Should().Be(0);
    }

    [TestMethod]
    public async Task GetRunningBetween_ReturnsEventsStillRunningBeforeTheEnd_HidingRoleEvents()
    {
        var now = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
        var midnight = new DateTime(2026, 12, 18, 23, 0, 0, DateTimeKind.Utc);
        var role = new IdentityRole("Bestuur") { NormalizedName = "BESTUUR" };
        Event Make(string title, DateTime start, DateTime end) => new()
        {
            Id = Guid.NewGuid(), Title = title, Description = "", CreatorId = TestUser.Id, StartDateTime = start, EndDateTime = end
        };
        var running = Make("Loopt", now.AddHours(-2), now.AddHours(1));
        var tonight = Make("Vanavond", now.AddHours(8), now.AddHours(10));
        var ended = Make("Afgelopen", now.AddHours(-4), now.AddHours(-1));
        var tomorrow = Make("Morgen", midnight.AddHours(1), midnight.AddHours(3));
        var restricted = Make("Bestuur", now.AddHours(3), now.AddHours(4));
        restricted.RequiredRoles = new List<IdentityRole> { role };
        _context.Event.AddRange(running, tonight, ended, tomorrow, restricted);
        running.Responses.Add(new EventResponse { EventId = running.Id, UserId = TestUser.Id, Status = EventResponseStatus.Accepted });
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        var member = await _repository.GetRunningBetween(now, midnight, ["User"], false);
        var admin = await _repository.GetRunningBetween(now, midnight, ["Admin"], true);

        member.Select(e => e.Title).Should().Equal("Loopt", "Vanavond");
        member[0].Responses.Should().ContainSingle(r => r.User != null && r.UserId == TestUser.Id);
        admin.Select(e => e.Title).Should().Equal("Loopt", "Bestuur", "Vanavond");
    }
}
