using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Application.Features.LiveDisplay.Commands.AddLiveDisplayMeme;
using SSSKL.Application.Features.LiveDisplay.Commands.DeleteLiveDisplayMeme;
using SSSKL.Application.Features.LiveDisplay.Commands.ImportDefaultMemes;
using SSSKL.Application.Features.LiveDisplay.Queries.GetLiveDisplayMemes;
using SSSKL.Application.Shared;
using SSSKL.Application.Test.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.LiveDisplay;

[TestClass]
public class LiveDisplayMemeHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 22, 0, 0, DateTimeKind.Utc);

    private ILiveDisplayMemeRepository _memes = null!;
    private IBlobStorageAgent _blobs = null!;
    private IAuditLog _audit = null!;
    private IGlobalSettingRepository _settings = null!;

    [TestInitialize]
    public void Setup()
    {
        _memes = Substitute.For<ILiveDisplayMemeRepository>();
        _blobs = Substitute.For<IBlobStorageAgent>();
        _audit = Substitute.For<IAuditLog>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _blobs.UploadFileToBlobAsync(default!, default!, default!).ReturnsForAnyArgs(ci =>
            new BlobStorageItem { FileName = ci.ArgAt<string>(0), ContentType = ci.ArgAt<string>(1) });
    }

    [TestMethod]
    public async Task GetAll_MapsImageUrls()
    {
        var meme = new LiveDisplayMeme { Id = Guid.NewGuid(), CreatedOn = Now };
        _memes.GetAll().Returns([meme]);

        var result = await new GetLiveDisplayMemesHandler(_memes).Handle(new GetLiveDisplayMemesQuery(), CancellationToken.None);

        result.Should().ContainSingle();
        result[0].Id.Should().Be(meme.Id);
        result[0].ImageUrl.Should().Be($"/api/v1/blob/meme/image/{meme.Id}");
        result[0].CreatedOn.Should().Be(Now);
    }

    [TestMethod]
    public async Task Add_ReencodesToJpeg_StoresAndAudits()
    {
        using var png = TestImages.PngStream(900, 600);
        var sut = new AddLiveDisplayMemeHandler(_memes, _blobs, _audit);

        var dto = await sut.Handle(new AddLiveDisplayMemeCommand(png, "image/png", "grap.png"), CancellationToken.None);

        dto.ImageUrl.Should().Be($"/api/v1/blob/meme/image/{dto.Id}");
        await _blobs.Received(1).UploadFileToBlobAsync(Arg.Is<string>(n => n.StartsWith("meme-") && n.EndsWith(".jpg")),
            "image/jpeg", Arg.Any<Stream>());
        await _memes.Received(1).Create(Arg.Is<LiveDisplayMeme>(m => m.Id == dto.Id && m.ContentType == "image/jpeg"));
        await _audit.Received(1).RecordAsync(
            Arg.Is<AuditRecord>(r => r.Action == AuditActions.LiveDisplayMemeAdded && r.TargetName == "grap.png"),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Add_Heic_ThrowsBeforeUploading()
    {
        using var image = new MemoryStream([1, 2, 3]);
        var sut = new AddLiveDisplayMemeHandler(_memes, _blobs, _audit);

        var act = () => sut.Handle(new AddLiveDisplayMemeCommand(image, "image/heic"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
        await _blobs.DidNotReceiveWithAnyArgs().UploadFileToBlobAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task Add_SaveFails_DeletesTheUploadedBlob()
    {
        using var png = TestImages.PngStream(10, 10);
        _memes.Create(Arg.Any<LiveDisplayMeme>()).ThrowsAsync(new InvalidOperationException("db down"));
        var sut = new AddLiveDisplayMemeHandler(_memes, _blobs, _audit);

        var act = () => sut.Handle(new AddLiveDisplayMemeCommand(png, "image/png"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<InvalidOperationException>();
        await _blobs.Received(1).DeleteFileToBlobAsync(Arg.Is<string>(n => n.StartsWith("meme-")));
    }

    [TestMethod]
    public async Task Delete_RemovesRowAndBlob()
    {
        var meme = new LiveDisplayMeme { Id = Guid.NewGuid(), FileName = "meme-1.jpg" };
        _memes.GetById(meme.Id).Returns(meme);
        var sut = new DeleteLiveDisplayMemeHandler(_memes, _blobs, _audit);

        await sut.Handle(new DeleteLiveDisplayMemeCommand(meme.Id), CancellationToken.None);

        await _memes.Received(1).Delete(meme.Id);
        await _blobs.Received(1).DeleteFileToBlobAsync("meme-1.jpg");
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.LiveDisplayMemeDeleted),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Delete_Unknown_ThrowsNotFound()
    {
        var sut = new DeleteLiveDisplayMemeHandler(_memes, _blobs, _audit);

        var act = () => sut.Handle(new DeleteLiveDisplayMemeCommand(Guid.NewGuid()), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<NotFoundException>();
        await _blobs.DidNotReceiveWithAnyArgs().DeleteFileToBlobAsync(default!);
    }

    private ImportDefaultMemesHandler ImportHandler() =>
        new(_memes, _blobs, _settings, NullLogger<ImportDefaultMemesHandler>.Instance);

    private static DefaultMeme Meme(string name) => new(name, () => TestImages.PngStream(20, 20));

    [TestMethod]
    public async Task Import_FirstTime_AddsEveryMeme_SkipsBrokenOnes_AndMarksDone()
    {
        var memes = new[] { Meme("a.jpg"), new DefaultMeme("broken.jpg", () => new MemoryStream([1, 2, 3])), Meme("b.jpg") };

        var count = await ImportHandler().Handle(new ImportDefaultMemesCommand(memes, Now), CancellationToken.None);

        count.Should().Be(2);
        await _memes.Received(2).Create(Arg.Any<LiveDisplayMeme>());
        await _settings.Received(1).Upsert(GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn, "2026-12-16T22:00:00.0000000Z");
    }

    [TestMethod]
    public async Task Import_AlreadyDone_DoesNothing()
    {
        _settings.GetByKey(GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn)
            .Returns(new GlobalSetting { Key = GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn, Value = "2026-12-01T00:00:00Z" });

        var count = await ImportHandler().Handle(new ImportDefaultMemesCommand([Meme("a.jpg")], Now), CancellationToken.None);

        count.Should().Be(0);
        await _memes.DidNotReceiveWithAnyArgs().Create(default!);
        await _settings.DidNotReceiveWithAnyArgs().Upsert(default!, default!);
    }

    [TestMethod]
    public async Task Import_AdminsAlreadyAddedMemes_OnlyMarksDone()
    {
        _memes.Count().Returns(3);

        var count = await ImportHandler().Handle(new ImportDefaultMemesCommand([Meme("a.jpg")], Now), CancellationToken.None);

        count.Should().Be(0);
        await _memes.DidNotReceiveWithAnyArgs().Create(default!);
        await _settings.Received(1).Upsert(GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn, Arg.Any<string>());
    }
}
