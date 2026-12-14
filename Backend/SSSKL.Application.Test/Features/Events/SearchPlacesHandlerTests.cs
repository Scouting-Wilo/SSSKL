using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Events.Queries.SearchPlaces;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class SearchPlacesHandlerTests
{
    private readonly IPlaceSearch _search = Substitute.For<IPlaceSearch>();

    private SearchPlacesHandler Sut() => new(_search);

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ab ")]
    public async Task Handle_ShortQuery_SearchesNothing(string? query)
    {
        // Act
        var result = await Sut().Handle(new SearchPlacesQuery(query), CancellationToken.None);

        // Assert
        result.Should().BeEmpty();
        await _search.DidNotReceiveWithAnyArgs().SearchAsync(default!, default, default);
    }

    [TestMethod]
    public async Task Handle_TrimsAndPassesTheQuery()
    {
        // Arrange
        var place = new PlaceDto("Clubhuis", "Utrecht", 52.1, 5.1);
        _search.SearchAsync("Clubhuis", SearchPlacesHandler.Limit, Arg.Any<CancellationToken>()).Returns([place]);

        // Act
        var result = await Sut().Handle(new SearchPlacesQuery("  Clubhuis "), CancellationToken.None);

        // Assert
        result.Should().Equal(place);
    }

    [TestMethod]
    public async Task Handle_LongQuery_IsCut()
    {
        // Act
        await Sut().Handle(new SearchPlacesQuery(new string('a', 500)), CancellationToken.None);

        // Assert
        await _search.Received(1).SearchAsync(new string('a', SearchPlacesHandler.MaxQueryLength), SearchPlacesHandler.Limit, Arg.Any<CancellationToken>());
    }
}
