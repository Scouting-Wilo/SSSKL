using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Events.Queries.GetEventSharePage;
using SSSKL.Application.Features.Events.Share;
using SSSKL.Application.Test.Util;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class EventSharePageTests
{
    private const string Site = "https://ssskl.example";

    private static Event NewEvent(EventImage? image = null) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Kamp <\"Wilo\"> & meer",
        Description = "<p>Eerste regel</p><p>Tweede &amp; laatste</p>",
        // 18:00 UTC is 20:00 in Amsterdam in summer
        StartDateTime = new DateTime(2026, 7, 4, 18, 0, 0, DateTimeKind.Utc),
        EndDateTime = new DateTime(2026, 7, 4, 21, 30, 0, DateTimeKind.Utc),
        LocationName = "Clubhuis, Wilo",
        Image = image
    };

    [TestMethod]
    public void Render_HasOpenGraphTags_Encoded()
    {
        var e = NewEvent();

        var html = EventSharePage.Render(e, Site, $"{Site}/share/events/{e.Id}");

        html.Should().Contain("<meta property=\"og:title\" content=\"Kamp &lt;&quot;Wilo&quot;&gt; &amp; meer\">")
            .And.Contain("<meta property=\"og:description\" content=\"za 4 juli 2026, 20:00–23:30 · Clubhuis, Wilo. Eerste regel Tweede &amp; laatste\">")
            .And.Contain($"<meta property=\"og:url\" content=\"{Site}/share/events/{e.Id}\">")
            .And.Contain($"<link rel=\"canonical\" href=\"{Site}/events/{e.Id}\">")
            .And.Contain($"<meta property=\"og:image\" content=\"{Site}/og/ssskl.jpg\">")
            .And.Contain("<meta property=\"og:image:width\" content=\"1200\">")
            .And.Contain("<meta property=\"og:image:height\" content=\"630\">")
            .And.Contain("<meta name=\"twitter:card\" content=\"summary_large_image\">")
            .And.NotContain("<script");
    }

    [TestMethod]
    public void Render_WithImage_UsesItsSocialPreview()
    {
        var image = new EventImage { Id = Guid.NewGuid() };

        var html = EventSharePage.Render(NewEvent(image), Site, Site + "/share");

        html.Should().Contain($"<meta property=\"og:image\" content=\"{Site}/api/v1/blob/event/image/{image.Id}/social-preview.jpg\">");
    }

    [TestMethod]
    public void DescribeWhen_OverSeveralDays_NamesTheEndDate()
    {
        // 23:00 UTC on 31 Dec is already 1 January in Amsterdam (winter time)
        var text = EventSharePage.DescribeWhen(
            new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc),
            new DateTime(2027, 1, 3, 11, 0, 0, DateTimeKind.Utc));

        text.Should().Be("vr 1 januari 2027, 00:00 t/m zo 3 januari 2027, 12:00");
    }

    [TestMethod]
    public void DescribeWhen_WithoutEnd_OnlyGivesTheStart()
    {
        var start = new DateTime(2026, 3, 2, 9, 5, 0, DateTimeKind.Utc);

        EventSharePage.DescribeWhen(start, start.AddHours(-1)).Should().Be("ma 2 maart 2026, 10:05");
    }

    [TestMethod]
    public void Describe_WithoutLocationOrText_IsTheDate()
    {
        var e = NewEvent();
        e.LocationName = " ";
        e.Description = "<p> </p>";

        EventSharePage.Describe(e, "za 4 juli 2026, 20:00").Should().Be("za 4 juli 2026, 20:00");
    }

    [TestMethod]
    public void Truncate_LongText_CutsAtAWordWithAnEllipsis()
    {
        var text = string.Join(' ', Enumerable.Repeat("woord", 60));

        var cut = EventSharePage.Truncate(text, EventSharePage.MaxDescriptionLength);

        cut.Length.Should().BeLessThanOrEqualTo(EventSharePage.MaxDescriptionLength);
        cut.Should().EndWith("woord…");
    }

    [TestMethod]
    public async Task Handler_UnknownEvent_ReturnsNull()
    {
        // An unconfigured substitute's GetById completes with null
        var repository = Substitute.For<IEventRepository>();

        var html = await new GetEventSharePageHandler(repository, new TestFeatureSwitches()).Handle(new GetEventSharePageQuery(Guid.NewGuid(), Site, Site), CancellationToken.None);

        html.Should().BeNull();
    }

    [TestMethod]
    public async Task Handler_KnownEvent_RendersWithoutTrailingSlash()
    {
        var e = NewEvent();
        var repository = Substitute.For<IEventRepository>();
        repository.GetById(e.Id).Returns(e);

        var html = await new GetEventSharePageHandler(repository, new TestFeatureSwitches()).Handle(new GetEventSharePageQuery(e.Id, Site + "/", Site + "/s"), CancellationToken.None);

        html.Should().Contain($"href=\"{Site}/events/{e.Id}\"");
    }

    [TestMethod]
    public async Task Handler_EventsSwitchedOff_ReturnsNull()
    {
        var e = NewEvent();
        var repository = Substitute.For<IEventRepository>();
        repository.GetById(e.Id).Returns(e);

        var html = await new GetEventSharePageHandler(repository, new TestFeatureSwitches(AppFeatures.Events))
            .Handle(new GetEventSharePageQuery(e.Id, Site, Site), CancellationToken.None);

        html.Should().BeNull();
    }
}
