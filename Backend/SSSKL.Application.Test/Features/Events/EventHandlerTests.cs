using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SSSKL.Application.Util;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using System.IO;
using System.Net.Mime;
using SSSKL.Application.Features.Events;
using SSSKL.Application.Features.Events.Commands.CreateEvent;
using SSSKL.Application.Features.Events.Commands.DeleteEvent;
using SSSKL.Application.Features.Events.Commands.RespondToEvent;
using SSSKL.Application.Features.Events.Commands.UpdateEvent;
using SSSKL.Application.Features.Events.Commands.UpdateEventImage;
using SSSKL.Application.Features.Events.Queries.GetEventById;
using SSSKL.Application.Features.Events.Queries.GetEvents;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class EventHandlerTests
{
    private IEventRepository _eventRepository = null!;
    private IBlobStorageAgent _blobStorageAgent = null!;
    private IUserRoleProvider _roleProvider = null!;
    private IEventNotifier _eventNotifier = null!;
    private readonly IEventPhotoRepository _photoRepository = Substitute.For<IEventPhotoRepository>();
    private IUserNotifier _userNotifier = null!;
    private IRoleRepository _roleRepository = null!;
    private IApplicationUserRepository _userRepository = null!;
    private FakeTimeProvider _timeProvider = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        _roleRepository = Substitute.For<IRoleRepository>();
        _userRepository = Substitute.For<IApplicationUserRepository>();
        // Every requested user exists unless a test says otherwise.
        _userRepository.GetByIds(Arg.Any<IEnumerable<string>>())
            .Returns(ci => ci.Arg<IEnumerable<string>>().Select(id => new ApplicationUser { Id = id }).ToList());

        _eventRepository = Substitute.For<IEventRepository>();
        _blobStorageAgent = Substitute.For<IBlobStorageAgent>();
        _roleProvider = Substitute.For<IUserRoleProvider>();
        _eventNotifier = Substitute.For<IEventNotifier>();
        _userNotifier = Substitute.For<IUserNotifier>();
        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));


        // CreateEvent reloads the event after adding it
        Event? added = null;
        _eventRepository.When(r => r.Add(Arg.Any<Event>())).Do(ci => added = ci.Arg<Event>());
        _eventRepository.GetById(Arg.Any<Guid>()).Returns(ci => added?.Id == ci.Arg<Guid>() ? added : null);
    }

    // The tests below were written against EventService; these helpers send the same calls to the handlers.

    private async Task<IEnumerable<EventDto>> GetAllEvents(int skip, int take, bool futureOnly, string? userId) =>
        (await new GetEventsHandler(_eventRepository, _roleProvider).Handle(new GetEventsQuery(skip, take, futureOnly, userId, null), CancellationToken.None)).Items;

    private async Task<int> GetCount(bool futureOnly, string? userId) =>
        (await new GetEventsHandler(_eventRepository, _roleProvider).Handle(new GetEventsQuery(0, 15, futureOnly, userId, null), CancellationToken.None)).TotalCount;

    private async Task<EventDto> GetEventById(Guid id) =>
        await new GetEventByIdHandler(_eventRepository, _roleProvider).Handle(new GetEventByIdQuery(id, null), CancellationToken.None);

    private async Task<Guid> CreateEvent(EventCreateDto dto, string creatorId) =>
        (await new CreateEventHandler(_eventRepository, _roleRepository, _userRepository, _blobStorageAgent, _eventNotifier, Substitute.For<IEventPollRepository>(), _roleProvider, _userNotifier, _timeProvider, NullLogger<CreateEventHandler>.Instance).Handle(new CreateEventCommand(dto, creatorId), CancellationToken.None)).Id;

    private async Task UpdateEvent(Guid id, EventCreateDto dto, string userId, bool isAdmin) =>
        await new UpdateEventHandler(_eventRepository, _roleRepository, _userRepository, _eventNotifier, _userNotifier, _timeProvider, NullLogger<UpdateEventHandler>.Instance).Handle(new UpdateEventCommand(id, dto, userId, isAdmin), CancellationToken.None);

    private async Task UpdateEventImage(Guid id, string userId, bool isAdmin, Stream imageContent, string contentType) =>
        await new UpdateEventImageHandler(_eventRepository, _blobStorageAgent, _eventNotifier).Handle(new UpdateEventImageCommand(id, userId, isAdmin, imageContent, contentType), CancellationToken.None);

    private async Task DeleteEvent(Guid id, string userId, bool isAdmin) =>
        await new DeleteEventHandler(_eventRepository, _eventNotifier, _photoRepository, _blobStorageAgent, _userNotifier, _timeProvider, NullLogger<DeleteEventHandler>.Instance).Handle(new DeleteEventCommand(id, userId, isAdmin), CancellationToken.None);

    private async Task RespondToEvent(Guid id, string userId, EventResponseStatus status) =>
        await new RespondToEventHandler(_eventRepository, _roleProvider, _timeProvider).Handle(new RespondToEventCommand(id, userId, status), CancellationToken.None);

    [TestMethod]
    public async Task GetAllEvents_AsAdmin_ShouldCallRepositoryWithIsAdminTrue()
    {
        // Arrange
        var userId = "admin-id";
        _roleProvider.GetRoles(userId).Returns(new List<string> { Roles.Admin });
        _eventRepository.GetAll(0, 15, false, Arg.Any<IList<string>>(), true, null)
            .Returns(new List<Event>());

        // Act
        var result = await GetAllEvents(0, 15, false, userId);

        // Assert
        result.Should().NotBeNull();
        await _eventRepository.Received(1).GetAll(0, 15, false, Arg.Is<IList<string>>(r => r.Contains(Roles.Admin)), true, null);
    }

    [TestMethod]
    public async Task GetCount_AsUser_ShouldCallRepositoryWithCorrectRoles()
    {
        // Arrange
        var userId = "user-id";
        var roles = new List<string> { "UserRole" };
        _roleProvider.GetRoles(userId).Returns(roles);
        _eventRepository.GetCount(true, Arg.Any<IList<string>>(), false, null).Returns(5);

        // Act
        var result = await GetCount(true, userId);

        // Assert
        result.Should().Be(5);
        await _eventRepository.Received(1).GetCount(true, Arg.Is<IList<string>>(r => r.SequenceEqual(roles)), false, null);
    }

    [TestMethod]
    public async Task GetEventById_ExistentId_ShouldReturnDto()
    {
        // Arrange
        var id = Guid.NewGuid();
        var e = new Event { Id = id, Title = "Test Event", Creator = new ApplicationUser { Name = "Creator" } };
        _eventRepository.GetById(id).Returns(e);

        // Act
        var result = await GetEventById(id);

        // Assert
        result.Should().NotBeNull();
        result.Title.Should().Be("Test Event");
    }

    [TestMethod]
    public async Task GetEventById_NonExistentId_ShouldThrowNotFoundException()
    {
        // Arrange
        var id = Guid.NewGuid();
        _eventRepository.GetById(id).Returns(default(Event)!);

        // Act & Assert
        await this.Invoking(s => s.GetEventById(id)).Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task CreateEvent_ValidDto_ShouldCallAddAndNotify()
    {
        // Arrange
        var dto = new EventCreateDto { Title = "New Event", StartDateTime = DateTime.Now, EndDateTime = DateTime.Now.AddHours(1) };
        var creatorId = "creator-id";
        
        // Mock the repository to set an ID on the event object
        _eventRepository.Add(Arg.Do<Event>(e => e.Id = Guid.NewGuid())).Returns(Task.CompletedTask);

        // Act
        var result = await CreateEvent(dto, creatorId);

        // Assert
        result.Should().NotBeEmpty();
        await _eventRepository.Received(1).Add(Arg.Is<Event>(e => e.Title == dto.Title && e.CreatorId == creatorId));
        await _eventNotifier.Received(1).NotifyEventChangedAsync();
    }

    [TestMethod]
    public async Task CreateEvent_NotifiesEveryMemberButTheCreator()
    {
        var start = new DateTime(2026, 6, 6, 18, 0, 0, DateTimeKind.Utc);
        _userRepository.GetConsumerIds().Returns(["creator-id", "anna", "bert"]);

        await CreateEvent(new EventCreateDto { Title = "BBQ", Description = "x", StartDateTime = start, EndDateTime = start.AddHours(3) }, "creator-id");

        await _userNotifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "anna", "bert" })),
            "Nieuw evenement: BBQ", "Zaterdag 6 juni om 20:00. Ga je mee?", Arg.Is<string>(l => l.StartsWith("/events/")),
            true, NotificationType.NewEvents);
    }

    [TestMethod]
    public async Task CreateEvent_WithRoles_NotifiesOnlyThoseRoles_AndAFailureDoesNotFailTheCreate()
    {
        var start = new DateTime(2026, 6, 2, 18, 0, 0, DateTimeKind.Utc);
        _roleRepository.GetByNames(Arg.Any<IEnumerable<string>>()).Returns([new IdentityRole { Name = "Leiding" }]);
        _roleRepository.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(["leider"]);
        _userNotifier.NotifyManyAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("push")));

        var id = await CreateEvent(new EventCreateDto
        {
            Title = "Leidingavond", Description = "x", StartDateTime = start, EndDateTime = start.AddHours(3), RequiredRoles = ["Leiding"]
        }, "creator-id");

        id.Should().NotBeEmpty();
        await _userNotifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "leider" })),
            Arg.Any<string>(), "Morgen om 20:00. Ga je mee?", Arg.Any<string>(), true, NotificationType.NewEvents);
        await _userRepository.DidNotReceive().GetConsumerIds();
    }

    [TestMethod]
    public async Task UpdateEvent_MovedStart_TellsThoseComing()
    {
        var id = Guid.NewGuid();
        var start = new DateTime(2026, 6, 10, 18, 0, 0, DateTimeKind.Utc);
        var e = new Event { Id = id, CreatorId = "creator-id", Title = "Kamp", StartDateTime = start, EndDateTime = start.AddHours(2), LocationName = "Clubhuis" };
        e.Responses.Add(new EventResponse { UserId = "yes", Status = EventResponseStatus.Accepted });
        e.Responses.Add(new EventResponse { UserId = "maybe", Status = EventResponseStatus.Maybe });
        e.Responses.Add(new EventResponse { UserId = "no", Status = EventResponseStatus.Declined });
        e.Responses.Add(new EventResponse { UserId = "creator-id", Status = EventResponseStatus.Accepted });
        _eventRepository.GetById(id).Returns(e);

        await UpdateEvent(id, new EventCreateDto
        {
            Title = "Kamp", Description = "x", StartDateTime = start.AddHours(1), EndDateTime = start.AddHours(3), LocationName = "Clubhuis"
        }, "creator-id", false);

        await _userNotifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "yes", "maybe" })),
            "Gewijzigd: Kamp", "Kamp is nu woensdag 10 juni om 21:00 in Clubhuis.", $"/events/{id}", true, NotificationType.EventReminders);
    }

    [TestMethod]
    public async Task UpdateEvent_OnlyTitleChanged_TellsNobody()
    {
        var id = Guid.NewGuid();
        var start = new DateTime(2026, 6, 10, 18, 0, 0, DateTimeKind.Utc);
        var e = new Event { Id = id, CreatorId = "creator-id", Title = "Kamp", StartDateTime = start, EndDateTime = start.AddHours(2) };
        e.Responses.Add(new EventResponse { UserId = "yes", Status = EventResponseStatus.Accepted });
        _eventRepository.GetById(id).Returns(e);

        await UpdateEvent(id, new EventCreateDto { Title = "Zomerkamp", Description = "x", StartDateTime = start, EndDateTime = start.AddHours(2) }, "creator-id", false);

        await _userNotifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default!, default!, default!, default, default, default);
    }

    [TestMethod]
    public async Task DeleteEvent_Upcoming_TellsThoseComingItIsCalledOff_ButNotAPastOne()
    {
        var upcoming = new Event { Id = Guid.NewGuid(), CreatorId = "creator-id", Title = "Kamp",
            StartDateTime = new DateTime(2026, 6, 10, 18, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 6, 10, 20, 0, 0, DateTimeKind.Utc) };
        upcoming.Responses.Add(new EventResponse { UserId = "yes", Status = EventResponseStatus.Accepted });
        var past = new Event { Id = Guid.NewGuid(), CreatorId = "creator-id", Title = "Oud",
            StartDateTime = new DateTime(2026, 5, 1, 18, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc) };
        past.Responses.Add(new EventResponse { UserId = "yes", Status = EventResponseStatus.Accepted });
        _eventRepository.GetById(upcoming.Id).Returns(upcoming);
        _eventRepository.GetById(past.Id).Returns(past);

        await DeleteEvent(upcoming.Id, "creator-id", false);
        await DeleteEvent(past.Id, "creator-id", false);

        await _userNotifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "yes" })),
            "Afgelast: Kamp", "Kamp van woensdag 10 juni om 20:00 gaat niet door.", "/events", true, NotificationType.EventReminders);
        await _userNotifier.ReceivedWithAnyArgs(1).NotifyManyAsync(default!, default!, default!, default, default, default);
    }

    [TestMethod]
    public async Task CreateEvent_Weekly_CreatesAnEventPerWeekWithShiftedTimes()
    {
        var added = new List<Event>();
        _eventRepository.When(r => r.Add(Arg.Any<Event>())).Do(ci =>
        {
            var e = ci.Arg<Event>();
            e.Id = Guid.NewGuid();
            added.Add(e);
        });
        _eventRepository.GetById(Arg.Any<Guid>()).Returns(ci => added.FirstOrDefault(e => e.Id == ci.Arg<Guid>()));
        var start = new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc);
        var dto = new EventCreateDto
        {
            Title = "Opkomst", Description = "x", StartDateTime = start, EndDateTime = start.AddHours(2),
            ResponseDeadline = start.AddDays(-1), Repeat = "weekly", RepeatUntil = new DateTime(2027, 1, 26),
        };

        var result = await new CreateEventHandler(_eventRepository, _roleRepository, _userRepository, _blobStorageAgent,
            _eventNotifier, Substitute.For<IEventPollRepository>(), _roleProvider, _userNotifier, _timeProvider, NullLogger<CreateEventHandler>.Instance).Handle(new CreateEventCommand(dto, "creator-id"), CancellationToken.None);

        added.Select(e => e.StartDateTime).Should().Equal(start, start.AddDays(7), start.AddDays(14), start.AddDays(21));
        added.Should().AllSatisfy(e => (e.EndDateTime - e.StartDateTime).Should().Be(TimeSpan.FromHours(2)));
        added[3].ResponseDeadline.Should().Be(start.AddDays(20));
        result.Id.Should().Be(added[0].Id);
        result.CreatedCount.Should().Be(4);
        await _eventNotifier.Received(1).NotifyEventChangedAsync();
    }

    [TestMethod]
    public async Task CreateEvent_RepeatingWithImage_UploadsACopyPerEvent()
    {
        var added = new List<Event>();
        _eventRepository.When(r => r.Add(Arg.Any<Event>())).Do(ci =>
        {
            var e = ci.Arg<Event>();
            e.Id = Guid.NewGuid();
            added.Add(e);
        });
        _eventRepository.GetById(Arg.Any<Guid>()).Returns(ci => added.FirstOrDefault(e => e.Id == ci.Arg<Guid>()));
        var uploaded = new List<long>();
        _blobStorageAgent.UploadFileToBlobAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(ci =>
            {
                uploaded.Add(ci.Arg<Stream>().Length - ci.Arg<Stream>().Position);
                return new BlobStorageItem { FileName = ci.ArgAt<string>(0), Uri = "https://blob/" + ci.ArgAt<string>(0), ContentType = "image/jpeg" };
            });
        var start = new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc);
        using var png = SSSKL.Application.Test.Util.TestImages.PngStream(40, 30);
        var dto = new EventCreateDto
        {
            Title = "Opkomst", Description = "x", StartDateTime = start, EndDateTime = start.AddHours(2),
            Repeat = "biweekly", RepeatUntil = new DateTime(2027, 1, 19),
            ImageContent = png, ImageContentType = new System.Net.Mime.ContentType("image/png"),
        };

        await new CreateEventHandler(_eventRepository, _roleRepository, _userRepository, _blobStorageAgent,
            _eventNotifier, Substitute.For<IEventPollRepository>(), _roleProvider, _userNotifier, _timeProvider, NullLogger<CreateEventHandler>.Instance).Handle(new CreateEventCommand(dto, "creator-id"), CancellationToken.None);

        added.Should().HaveCount(2);
        uploaded.Should().HaveCount(2).And.AllSatisfy(length => length.Should().BeGreaterThan(0));
        added.Select(e => e.Image!.Id).Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public async Task CreateEvent_WithLocation_ShouldSetLocationFields()
    {
        // Arrange
        var dto = new EventCreateDto 
        { 
            Title = "Map Event", 
            LocationName = "Schwerin",
            Latitude = 53.6353,
            Longitude = 11.4003,
            StartDateTime = DateTime.Now, 
            EndDateTime = DateTime.Now.AddHours(1) 
        };
        var creatorId = "creator-id";

        // Act
        await CreateEvent(dto, creatorId);

        // Assert
        await _eventRepository.Received(1).Add(Arg.Is<Event>(e => 
            e.LocationName == "Schwerin" && 
            e.Latitude == 53.6353 && 
            e.Longitude == 11.4003));
    }

    [TestMethod]
    public async Task CreateEvent_WithRoles_ShouldFetchRolesFromDb()
    {
        // Arrange
        var roleName = "Participant";
        _roleRepository.GetByNames(Arg.Any<IEnumerable<string>>())
            .Returns(new List<Microsoft.AspNetCore.Identity.IdentityRole> { new(roleName) });

        var dto = new EventCreateDto 
        { 
            Title = "Role Event", 
            RequiredRoles = new List<string> { roleName } 
        };

        // Act
        await CreateEvent(dto, "creator-id");

        // Assert
        await _eventRepository.Received(1).Add(Arg.Is<Event>(e => e.RequiredRoles.Any(r => r.Name == roleName)));
    }

    [TestMethod]
    public async Task UpdateEvent_AsCreator_ShouldUpdateAndNotify()
    {
        // Arrange
        var id = Guid.NewGuid();
        var creatorId = "creator-id";
        var e = new Event { Id = id, CreatorId = creatorId, Title = "Old Title" };
        _eventRepository.GetById(id).Returns(e);

        var dto = new EventCreateDto { Title = "New Title" };

        // Act
        await UpdateEvent(id, dto, creatorId, false);

        // Assert
        e.Title.Should().Be("New Title");
        await _eventRepository.Received(1).Update(e);
        await _eventNotifier.Received(1).NotifyEventChangedAsync();
    }

    [TestMethod]
    public async Task UpdateEventImage_AsCreator_ShouldUploadReplacementImageAndNotify()
    {
        // Arrange
        var id = Guid.NewGuid();
        var creatorId = "creator-id";
        var existing = new Event
        {
            Id = id,
            CreatorId = creatorId,
            Title = "Event Title",
            Image = new EventImage { Id = Guid.NewGuid(), FileName = "old.png", ContentType = "image/png", Uri = "https://old.example/image.png" }
        };

        _eventRepository.GetById(id).Returns(existing);
        _blobStorageAgent.UploadFileToBlobAsync(Arg.Any<string>(), "image/jpeg", Arg.Any<Stream>())
            .Returns(new BlobStorageItem { FileName = "new.png", ContentType = "image/png", Uri = "https://new.example/new.png" });

        using var stream = PngStream();

        // Act
        await UpdateEventImage(id, creatorId, false, stream, "image/png");

        // Assert
        existing.Image.Should().NotBeNull();
        existing.Image!.Uri.Should().Be("https://new.example/new.png");
        await _eventRepository.Received(1).UpdateImage(id, Arg.Is<EventImage>(img =>
            img.Uri == "https://new.example/new.png" && img.FileName == "new.png"));
        await _eventNotifier.Received(1).NotifyEventChangedAsync();
    }

    [TestMethod]
    public async Task UpdateEvent_WithLocation_ShouldUpdateLocationFields()
    {
        // Arrange
        var id = Guid.NewGuid();
        var creatorId = "creator-id";
        var e = new Event { Id = id, CreatorId = creatorId, Title = "Old Title", LocationName = "Old Location" };
        _eventRepository.GetById(id).Returns(e);

        var dto = new EventCreateDto 
        { 
            Title = "New Title", 
            LocationName = "New Location",
            Latitude = 1.23,
            Longitude = 4.56
        };

        // Act
        await UpdateEvent(id, dto, creatorId, false);

        // Assert
        e.LocationName.Should().Be("New Location");
        e.Latitude.Should().Be(1.23);
        e.Longitude.Should().Be(4.56);
        await _eventRepository.Received(1).Update(e);
    }

    [TestMethod]
    public async Task UpdateEventImage_WhenImageAlreadyExists_ShouldReplaceImageEntityWithNewId()
    {
        // Arrange
        var id = Guid.NewGuid();
        var creatorId = "creator-id";
        var existingImage = new EventImage
        {
            Id = Guid.NewGuid(),
            FileName = "old-event-image.png",
            Uri = "https://storage.example.com/old-event-image.png",
            ContentType = "image/png",
            CreatedOn = DateTime.UtcNow.AddDays(-1)
        };

        var e = new Event
        {
            Id = id,
            CreatorId = creatorId,
            Title = "Old Title",
            Description = "Old Description",
            StartDateTime = DateTime.UtcNow,
            EndDateTime = DateTime.UtcNow.AddHours(2),
            Image = existingImage
        };

        _eventRepository.GetById(id).Returns(e);
        _blobStorageAgent.UploadFileToBlobAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(new BlobStorageItem
            {
                Id = Guid.NewGuid(),
                FileName = "new-event-image.png",
                Uri = "https://storage.example.com/new-event-image.png",
                ContentType = "image/png",
                CreatedOn = DateTime.UtcNow
            });

        using var stream = PngStream();

        // Act
        await UpdateEventImage(id, creatorId, false, stream, "image/png");

        // Assert
        e.Image.Should().NotBeNull();
        e.Image!.Id.Should().NotBe(existingImage.Id);
        e.Image.FileName.Should().Be("new-event-image.png");
        e.Image.Uri.Should().Be("https://storage.example.com/new-event-image.png");
        e.Image.ContentType.Should().Be("image/png");
        await _eventRepository.Received(1).UpdateImage(id, Arg.Is<EventImage>(img =>
            img.Id != existingImage.Id &&
            img.FileName == "new-event-image.png" &&
            img.Uri == "https://storage.example.com/new-event-image.png" &&
            img.ContentType == "image/png"));
        await _blobStorageAgent.Received(1).DeleteFileToBlobAsync(existingImage.FileName);
    }

    [TestMethod]
    public async Task UpdateEvent_AsNonCreatorNonAdmin_ShouldThrowUnauthorized()
    {
        // Arrange
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id" };
        _eventRepository.GetById(id).Returns(e);

        var dto = new EventCreateDto { Title = "Illegally Updated" };

        // Act & Assert
        await this.Invoking(s => s.UpdateEvent(id, dto, "hacker-id", false)).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task DeleteEvent_AsAdmin_ShouldDeleteAndNotify()
    {
        // Arrange
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id" };
        _eventRepository.GetById(id).Returns(e);

        // Act
        await DeleteEvent(id, "admin-id", true);

        // Assert
        await _eventRepository.Received(1).Delete(id);
        await _eventNotifier.Received(1).NotifyEventChangedAsync();
    }

    [TestMethod]
    public async Task RespondToEvent_NoExistingResponse_ShouldAddResponse()
    {
        // Arrange
        var id = Guid.NewGuid();
        var userId = "user-id";
        var e = new Event { Id = id };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, userId).Returns(default(EventResponse)!);

        // Act
        await RespondToEvent(id, userId, EventResponseStatus.Accepted);

        // Assert
        await _eventRepository.Received(1).AddResponse(Arg.Is<EventResponse>(r => r.EventId == id && r.UserId == userId && r.Status == EventResponseStatus.Accepted));
    }

    [TestMethod]
    public async Task RespondToEvent_AfterDeadline_ShouldThrowConflict()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, ResponseDeadline = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(-1) };
        _eventRepository.GetById(id).Returns(e);

        await this.Invoking(s => s.RespondToEvent(id, "user-id", EventResponseStatus.Declined)).Should().ThrowAsync<ConflictException>();
        await _eventRepository.DidNotReceive().AddResponse(Arg.Any<EventResponse>());
    }

    [TestMethod]
    public async Task RespondToEvent_BeforeDeadline_ShouldAddResponse()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, ResponseDeadline = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(1) };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, "user-id").Returns(default(EventResponse)!);

        await RespondToEvent(id, "user-id", EventResponseStatus.Accepted);

        await _eventRepository.Received(1).AddResponse(Arg.Any<EventResponse>());
    }

    [TestMethod]
    public async Task RespondToEvent_AcceptWhenFull_ShouldThrowConflict()
    {
        var id = Guid.NewGuid();
        var e = new Event
        {
            Id = id,
            MaxAttendees = 1,
            Responses = [new EventResponse { EventId = id, UserId = "other", Status = EventResponseStatus.Accepted }]
        };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, "user-id").Returns(default(EventResponse)!);

        await this.Invoking(s => s.RespondToEvent(id, "user-id", EventResponseStatus.Accepted)).Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task RespondToEvent_DeclineWhenFull_ShouldAddResponse()
    {
        var id = Guid.NewGuid();
        var e = new Event
        {
            Id = id,
            MaxAttendees = 1,
            Responses = [new EventResponse { EventId = id, UserId = "other", Status = EventResponseStatus.Accepted }]
        };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, "user-id").Returns(default(EventResponse)!);

        await RespondToEvent(id, "user-id", EventResponseStatus.Declined);

        await _eventRepository.Received(1).AddResponse(Arg.Is<EventResponse>(r => r.Status == EventResponseStatus.Declined));
    }

    [TestMethod]
    public async Task RespondToEvent_AcceptAgainWhenFull_ShouldKeepAcceptance()
    {
        var id = Guid.NewGuid();
        var mine = new EventResponse { EventId = id, UserId = "user-id", Status = EventResponseStatus.Accepted };
        var e = new Event { Id = id, MaxAttendees = 1, Responses = [mine] };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, "user-id").Returns(mine);

        await RespondToEvent(id, "user-id", EventResponseStatus.Accepted);

        await _eventRepository.Received(1).UpdateResponse(mine);
    }

    [TestMethod]
    public void ToDto_MapsDeadlineAndCapacity()
    {
        var e = new Event
        {
            Id = Guid.NewGuid(),
            ResponseDeadline = DateTime.UtcNow.AddDays(-1),
            MaxAttendees = 1,
            Responses = [new EventResponse { UserId = "a", Status = EventResponseStatus.Accepted }]
        };

        var dto = e.ToDto(null);

        dto.ResponseDeadline.Should().Be(e.ResponseDeadline);
        dto.MaxAttendees.Should().Be(1);
        dto.ResponsesClosed.Should().BeTrue();
        dto.IsFull.Should().BeTrue();
    }

    [TestMethod]
    public async Task RespondToEvent_ExistingResponse_ShouldUpdateResponse()
    {
        // Arrange
        var id = Guid.NewGuid();
        var userId = "user-id";
        var e = new Event { Id = id };
        var existingResponse = new EventResponse { EventId = id, UserId = userId, Status = EventResponseStatus.Declined };
        _eventRepository.GetById(id).Returns(e);
        _eventRepository.GetResponse(id, userId).Returns(existingResponse);

        // Act
        await RespondToEvent(id, userId, EventResponseStatus.Accepted);

        // Assert
        existingResponse.Status.Should().Be(EventResponseStatus.Accepted);
        await _eventRepository.Received(1).UpdateResponse(existingResponse);
    }

    [TestMethod]
    public async Task CreateEvent_WithImage_ShouldUploadItReencodedAsJpeg()
    {
        // Arrange
        using var stream = PngStream();
        var dto = new EventCreateDto
        {
            Title = "Image Event",
            ImageContent = stream,
            ImageContentType = new ContentType("image/png")
        };

        _blobStorageAgent.UploadFileToBlobAsync(Arg.Any<string>(), "image/jpeg", Arg.Any<Stream>())
            .Returns(new BlobStorageItem { Id = Guid.NewGuid(), FileName = "test.jpg", Uri = "http://test.com/test.jpg", ContentType = "image/jpeg" });

        // Act
        await CreateEvent(dto, "creator-id");

        // Assert
        await _eventRepository.Received(1).Add(Arg.Is<Event>(e => e.Image != null));
        await _blobStorageAgent.Received(1).UploadFileToBlobAsync(Arg.Is<string>(n => n.EndsWith(".jpg")), "image/jpeg", Arg.Any<Stream>());
    }

    [TestMethod]
    public async Task CreateEvent_WithHeicImage_IsRefusedInDutch()
    {
        // The server can't decode HEIC, so it is refused instead of stored with its metadata.
        using var stream = new MemoryStream(new byte[] { 0, 1, 2 });
        var dto = new EventCreateDto
        {
            Title = "Heic Event",
            ImageContent = stream,
            ImageContentType = new ContentType("image/heic")
        };

        var act = () => CreateEvent(dto, "creator-id");

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.HeicMessage);
        await _blobStorageAgent.DidNotReceive().UploadFileToBlobAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Stream>());
    }

    [TestMethod]
    public async Task CreateEvent_WithUndecodableImage_IsRefused()
    {
        using var stream = new MemoryStream(new byte[] { 0, 1, 2 });
        var dto = new EventCreateDto
        {
            Title = "Broken",
            ImageContent = stream,
            ImageContentType = new ContentType("image/png")
        };

        var act = () => CreateEvent(dto, "creator-id");

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.UnreadableMessage);
    }

    [TestMethod]
    public async Task UpdateEventImage_WithUndecodableImage_IsRefusedAndKeepsTheOldImage()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, Title = "Kamp", CreatorId = "creator-id" };
        _eventRepository.GetById(id).Returns(e);

        using var stream = new MemoryStream([1, 2, 3]);
        var act = () => UpdateEventImage(id, "creator-id", false, stream, "image/png");

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.UnreadableMessage);
        await _eventRepository.DidNotReceive().UpdateImage(Arg.Any<Guid>(), Arg.Any<EventImage>());
    }

    private static MemoryStream PngStream() => SSSKL.Application.Test.Util.TestImages.PngStream(8, 6);

    [TestMethod]
    public async Task CreateEvent_WithUnsafeImageContentType_ShouldThrowArgumentException()
    {
        // Arrange
        using var stream = new MemoryStream(new byte[] { 0, 1, 2 });
        var dto = new EventCreateDto
        {
            Title = "Unsafe Image Event",
            ImageContent = stream,
            ImageContentType = new ContentType("text/html")
        };

        // Act
        var act = () => CreateEvent(dto, "creator-id");

        // Assert
        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.UnreadableMessage);
    }

    [TestMethod]
    public async Task RespondToEvent_NotAuthorizedRole_ShouldThrowUnauthorized()
    {
        // Arrange
        var id = Guid.NewGuid();
        var userId = "user-id";
        var role = new Microsoft.AspNetCore.Identity.IdentityRole("RequiredRole");
        var e = new Event { Id = id, RequiredRoles = new List<Microsoft.AspNetCore.Identity.IdentityRole> { role } };
        
        _eventRepository.GetById(id).Returns(e);
        _roleProvider.GetRoles(userId).Returns(new List<string> { "OtherRole" });

        // Act & Assert
        await this.Invoking(s => s.RespondToEvent(id, userId, EventResponseStatus.Accepted)).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task CreateEvent_WithMaliciousDescription_ShouldSanitizeHtml()
    {
        // Arrange
        var html = @"<script>alert('xss')</script><div onload=""alert('xss')"""
            + @"style=""background-color: rgba(0, 0, 0, 1)"">Test<img src=""test.png"""
            + @"style=""background-image: url(javascript:alert('xss')); margin: 10px""></div>";
        var expected = @"<div style=""background-color: rgba(0, 0, 0, 1)"">"
            + @"Test<img src=""test.png"" style=""margin: 10px""></div>";

        var dto = new EventCreateDto { Title = "Sanitized Event", Description = html };
        var creatorId = "creator-id";

        // Act
        await CreateEvent(dto, creatorId);

        // Assert
        await _eventRepository.Received(1).Add(Arg.Is<Event>(e => e.Description == expected));
    }

    [TestMethod]
    public async Task CreateEvent_WithOrganisers_ShouldAddCoOrganisersWithoutCreator()
    {
        var dto = new EventCreateDto
        {
            Title = "Kamp", Description = "x", StartDateTime = DateTime.UtcNow, EndDateTime = DateTime.UtcNow.AddHours(1),
            OrganiserIds = ["creator-id", "co-1", "co-2", "co-1", ""]
        };

        await CreateEvent(dto, "creator-id");

        var added = _eventRepository.ReceivedCalls().Single(c => c.GetMethodInfo().Name == nameof(IEventRepository.Add)).GetArguments()[0] as Event;
        added!.Organisers.Select(o => o.UserId).Should().Equal("co-1", "co-2");
    }

    [TestMethod]
    public async Task CreateEvent_WithUnknownOrganiser_ShouldThrowArgumentException()
    {
        _userRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { new() { Id = "co-1" } });
        var dto = new EventCreateDto
        {
            Title = "Kamp", Description = "x", StartDateTime = DateTime.UtcNow, EndDateTime = DateTime.UtcNow.AddHours(1),
            OrganiserIds = ["co-1", "ghost"]
        };

        await this.Invoking(s => s.CreateEvent(dto, "creator-id")).Should().ThrowAsync<ArgumentException>();
        await _eventRepository.DidNotReceive().Add(Arg.Any<Event>());
    }

    [TestMethod]
    public async Task UpdateEvent_AsCoOrganiser_ShouldUpdate()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id", Organisers = [new EventOrganiser { EventId = id, UserId = "co-1" }] };
        _eventRepository.GetById(id).Returns(e);

        await UpdateEvent(id, new EventCreateDto { Title = "Nieuw" }, "co-1", false);

        await _eventRepository.Received(1).Update(Arg.Is<Event>(x => x.Title == "Nieuw"));
    }

    [TestMethod]
    public async Task UpdateEvent_WithoutOrganiserIds_ShouldKeepOrganisers()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id", Organisers = [new EventOrganiser { EventId = id, UserId = "co-1" }] };
        _eventRepository.GetById(id).Returns(e);

        await UpdateEvent(id, new EventCreateDto { Title = "Nieuw" }, "creator-id", false);

        await _eventRepository.Received(1).Update(Arg.Is<Event>(x => x.Organisers.Single().UserId == "co-1"));
        await _userRepository.DidNotReceive().GetByIds(Arg.Any<IEnumerable<string>>());
    }

    [TestMethod]
    public async Task UpdateEvent_WithOrganiserIds_ShouldReplaceOrganisers()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id", Organisers = [new EventOrganiser { EventId = id, UserId = "co-1" }] };
        _eventRepository.GetById(id).Returns(e);

        await UpdateEvent(id, new EventCreateDto { Title = "Nieuw", OrganiserIds = ["creator-id", "co-2"] }, "co-1", false);

        await _eventRepository.Received(1).Update(Arg.Is<Event>(x => x.Organisers.Single().UserId == "co-2"));
    }

    [TestMethod]
    public async Task UpdateEventImage_AsCoOrganiser_ShouldUpload()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, Title = "Kamp", CreatorId = "creator-id", Organisers = [new EventOrganiser { EventId = id, UserId = "co-1" }] };
        _eventRepository.GetById(id).Returns(e);
        _blobStorageAgent.UploadFileToBlobAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(new BlobStorageItem { FileName = "f.png", Uri = "https://x/f.png", ContentType = "image/png" });

        using var stream = PngStream();
        await UpdateEventImage(id, "co-1", false, stream, "image/png");

        await _eventRepository.Received(1).UpdateImage(id, Arg.Any<EventImage>());
    }

    [TestMethod]
    public async Task DeleteEvent_AsCoOrganiser_ShouldThrowUnauthorized()
    {
        var id = Guid.NewGuid();
        var e = new Event { Id = id, CreatorId = "creator-id", Organisers = [new EventOrganiser { EventId = id, UserId = "co-1" }] };
        _eventRepository.GetById(id).Returns(e);

        await this.Invoking(s => s.DeleteEvent(id, "co-1", false)).Should().ThrowAsync<UnauthorizedAccessException>();
        await _eventRepository.DidNotReceive().Delete(Arg.Any<Guid>());
    }

    [TestMethod]
    public async Task GetEventById_ShouldListCreatorFirstThenCoOrganisers()
    {
        var id = Guid.NewGuid();
        var e = new Event
        {
            Id = id, CreatorId = "creator-id", Creator = new ApplicationUser { Id = "creator-id", Name = "Zoë" },
            Organisers =
            [
                new EventOrganiser { EventId = id, UserId = "co-2", User = new ApplicationUser { Id = "co-2", Name = "Bram" } },
                new EventOrganiser { EventId = id, UserId = "co-1", User = new ApplicationUser { Id = "co-1", Name = "Anna" } }
            ]
        };
        _eventRepository.GetById(id).Returns(e);

        var result = await GetEventById(id);

        result.Organisers.Select(o => o.UserId).Should().Equal("creator-id", "co-1", "co-2");
        result.Organisers[0].UserName.Should().Be("Zoë");
        result.CreatorId.Should().Be("creator-id");
    }
}
