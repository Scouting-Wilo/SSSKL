using System.IO.Compression;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SSSKL.Application.Features.Events.Photos;
using SSSKL.Application.Shared;
using SSSKL.Application.Test.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class EventPhotoHandlerTests
{
    private static readonly Guid EventId = Guid.NewGuid();

    private IEventRepository _events = null!;
    private IEventPhotoRepository _photos = null!;
    private IUserRoleProvider _roles = null!;
    private IGlobalSettingRepository _settings = null!;
    private IApplicationUserRepository _users = null!;
    private IBlobStorageAgent _blobs = null!;
    private Event _event = null!;

    [TestInitialize]
    public void Setup()
    {
        _event = new Event { Id = EventId, Title = "Kamp", CreatorId = "creator" };
        _events = Substitute.For<IEventRepository>();
        _events.GetById(EventId).Returns(_event);
        _photos = Substitute.For<IEventPhotoRepository>();
        _photos.GetForEvent(EventId).Returns([]);
        _roles = Substitute.For<IUserRoleProvider>();
        _roles.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _roles.GetRoles("admin").Returns([Roles.Admin]);
        _roles.GetRoles("kiosk").Returns([Roles.Kiosk]);
        _settings = Substitute.For<IGlobalSettingRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _users.GetById(Arg.Any<string>()).Returns(ci => new ApplicationUser { Id = ci.Arg<string>(), Name = "Sanne", Surname = "B" });
        _blobs = Substitute.For<IBlobStorageAgent>();
        _blobs.UploadFileToBlobAsync(default!, default!, default!).ReturnsForAnyArgs(ci =>
            new BlobStorageItem { FileName = ci.ArgAt<string>(0), ContentType = ci.ArgAt<string>(1) });
    }

    private Task<Contracts.Dto.Api.v1.EventPhotoDto> Add(string userId, Stream? image = null) =>
        new AddEventPhotoHandler(_events, _photos, _roles, _settings, _users, _blobs)
            .Handle(new AddEventPhotoCommand(EventId, userId, image ?? TestImages.JpegStream(1600, 1200), "image/jpeg"), CancellationToken.None)
            .AsTask();

    private Task Delete(Guid photoId, string userId) =>
        new DeleteEventPhotoHandler(_events, _photos, _roles, _blobs)
            .Handle(new DeleteEventPhotoCommand(EventId, photoId, userId), CancellationToken.None).AsTask();

    private static EventPhoto Photo(string uploader) => new()
    {
        Id = Guid.NewGuid(), EventId = EventId, UploadedById = uploader, FileName = "p.jpg", ThumbnailFileName = "p-thumb.jpg",
        UploadedBy = new ApplicationUser { Id = uploader, Name = "Bert", Surname = "V" }
    };

    [TestMethod]
    public async Task Add_StoresThePhotoAndASquareThumbnail()
    {
        var uploads = new Dictionary<string, byte[]>();
        _blobs.UploadFileToBlobAsync(default!, default!, default!).ReturnsForAnyArgs(ci =>
        {
            uploads[ci.ArgAt<string>(0)] = TestImages.ReadAll(ci.ArgAt<Stream>(2));
            return new BlobStorageItem { FileName = ci.ArgAt<string>(0), ContentType = ci.ArgAt<string>(1) };
        });

        var dto = await Add("member");

        await _blobs.Received(1).UploadFileToBlobAsync(Arg.Is<string>(n => n.StartsWith("event-photo-") && !n.Contains("thumb")), "image/jpeg", Arg.Any<Stream>());
        var thumbnail = uploads.Single(u => u.Key.EndsWith("-thumb.jpg")).Value;
        TestImages.Inspect(thumbnail).Width.Should().Be(EventPhoto.ThumbnailSize);
        TestImages.Inspect(thumbnail).Height.Should().Be(EventPhoto.ThumbnailSize);
        TestImages.Inspect(uploads.Single(u => !u.Key.Contains("thumb")).Value).Width.Should().Be(1600);
        await _photos.Received(1).Add(Arg.Is<EventPhoto>(p => p.EventId == EventId && p.UploadedById == "member"));
        dto.ThumbnailUrl.Should().Be($"/api/v1/blob/event/photo/{dto.Id}/thumbnail");
        dto.UploadedByName.Should().Be("Sanne B");
        dto.CanDelete.Should().BeTrue();
    }

    [TestMethod]
    public async Task Add_AtTheCap_IsRefused()
    {
        _settings.GetByKey(GlobalSettingsKeys.EventPhotosMaxPerEvent).Returns(new GlobalSetting { Key = GlobalSettingsKeys.EventPhotosMaxPerEvent, Value = "2" });
        _photos.CountForEvent(EventId).Returns(2);

        await FluentActions.Awaiting(() => Add("member")).Should().ThrowAsync<ConflictException>().WithMessage("*2 foto's*");
        await _blobs.DidNotReceiveWithAnyArgs().UploadFileToBlobAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task Add_ByAKiosk_IsRefused()
    {
        await FluentActions.Awaiting(() => Add("kiosk")).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task Add_SavingFails_DeletesTheUploadedFiles()
    {
        _photos.Add(Arg.Any<EventPhoto>()).Returns(Task.FromException(new InvalidOperationException("db")));

        await FluentActions.Awaiting(() => Add("member")).Should().ThrowAsync<InvalidOperationException>();
        await _blobs.Received(2).DeleteFileToBlobAsync(Arg.Any<string>());
    }

    [TestMethod]
    public async Task Add_HiddenEvent_IsNotFound()
    {
        _event.RequiredRoles = [new Microsoft.AspNetCore.Identity.IdentityRole("Stam")];

        await FluentActions.Awaiting(() => Add("member")).Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    [DataRow("bert", true)]
    [DataRow("creator", true)]
    [DataRow("admin", true)]
    [DataRow("someone", false)]
    public async Task Delete_UploaderOrganiserOrAdmin(string userId, bool allowed)
    {
        var photo = Photo("bert");
        _photos.GetById(photo.Id).Returns(photo);

        var act = () => Delete(photo.Id, userId);

        if (allowed)
        {
            await act();
            await _photos.Received(1).Delete(photo.Id);
            await _blobs.Received(1).DeleteFileToBlobAsync("p.jpg");
            await _blobs.Received(1).DeleteFileToBlobAsync("p-thumb.jpg");
        }
        else
        {
            await FluentActions.Awaiting(act).Should().ThrowAsync<UnauthorizedAccessException>();
            await _photos.DidNotReceiveWithAnyArgs().Delete(default);
        }
    }

    [TestMethod]
    public async Task Delete_PhotoOfAnotherEvent_IsNotFound()
    {
        var photo = Photo("bert");
        photo.EventId = Guid.NewGuid();
        _photos.GetById(photo.Id).Returns(photo);

        await FluentActions.Awaiting(() => Delete(photo.Id, "admin")).Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task Get_ListsPhotosWithWhoMayDeleteThem()
    {
        _photos.GetForEvent(EventId).Returns([Photo("bert"), Photo("sanne")]);

        var list = await new GetEventPhotosHandler(_events, _photos, _roles, _settings)
            .Handle(new GetEventPhotosQuery(EventId, "sanne"), CancellationToken.None);

        list.Items.Select(p => p.CanDelete).Should().Equal(false, true);
        list.Items[0].UploadedByName.Should().Be("Bert V");
        list.CanUpload.Should().BeTrue();
        list.MaxPhotos.Should().Be(GlobalSettingsKeys.DefaultEventPhotosMaxPerEvent);
    }

    [TestMethod]
    public async Task Get_KioskCannotUpload()
    {
        var list = await new GetEventPhotosHandler(_events, _photos, _roles, _settings)
            .Handle(new GetEventPhotosQuery(EventId, "kiosk"), CancellationToken.None);

        list.CanUpload.Should().BeFalse();
    }

    private Task<EventPhotosArchive> Archive(string userId) =>
        new GetEventPhotosArchiveHandler(_events, _photos, _roles, _blobs, NullLogger<GetEventPhotosArchiveHandler>.Instance)
            .Handle(new GetEventPhotosArchiveQuery(EventId, userId), CancellationToken.None).AsTask();

    [TestMethod]
    public async Task Archive_ZipsEveryPhotoInUploadOrder_AndSkipsAMissingFile()
    {
        _event.Title = "Kamp: zomer/2026";
        var first = Photo("a");
        first.FileName = "first.jpg";
        first.CreatedOn = new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc);
        var lost = Photo("b");
        lost.FileName = "lost.jpg";
        lost.CreatedOn = first.CreatedOn.AddMinutes(1);
        var last = Photo("c");
        last.FileName = "last.jpg";
        last.CreatedOn = first.CreatedOn.AddMinutes(2);
        last.UploadedBy = null!;
        _photos.GetForEvent(EventId).Returns([last, lost, first]);
        _blobs.OpenDownloadStreamAsync("first.jpg").Returns(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        _blobs.OpenDownloadStreamAsync("lost.jpg").Returns(Task.FromException<Stream>(new NotFoundException("gone")));
        _blobs.OpenDownloadStreamAsync("last.jpg").Returns(_ => Task.FromResult<Stream>(new MemoryStream([4, 5])));

        var archive = await Archive("member");
        using var output = new MemoryStream();
        await archive.WriteToAsync(output, CancellationToken.None);

        archive.FileName.Should().Be("Kamp zomer 2026 - foto's.zip");
        archive.Count.Should().Be(3);
        output.Position = 0;
        using var zip = new ZipArchive(output, ZipArchiveMode.Read);
        zip.Entries.Select(e => e.FullName).Should().Equal("001 Bert V.jpg", "003.jpg");
        zip.Entries[0].Length.Should().Be(3);
    }

    [TestMethod]
    public async Task Archive_WithoutPhotos_IsNotFound()
    {
        var act = () => Archive("member");

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task Archive_OfAnEventYouMayNotSee_IsRefused()
    {
        _event.RequiredRoles = [new IdentityRole("Bestuur")];
        _photos.GetForEvent(EventId).Returns([Photo("a")]);

        var act = () => Archive("member");

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
