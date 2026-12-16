using AwesomeAssertions;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class LiveDisplayMemeRepositoryTests : RepositoryTest
{
    private LiveDisplayMemeRepository _sut = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        InitializeDatabase();
        _sut = new LiveDisplayMemeRepository(new MockDbContextFactory(GetOptions()));
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    private static LiveDisplayMeme Meme(string fileName, DateTime createdOn) => new()
    {
        Id = Guid.NewGuid(), FileName = fileName, ContentType = "image/jpeg", Uri = fileName, CreatedOn = createdOn
    };

    [TestMethod]
    public async Task CreateGetCountDelete_OnlySeeMemes_NewestFirst()
    {
        var old = Meme("old.jpg", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var recent = Meme("new.jpg", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        await _sut.Create(old);
        await _sut.Create(recent);
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            // Other blobs share the table and must not show up as memes.
            context.ProductImage.Add(new ProductImage { Id = Guid.NewGuid(), FileName = "p.jpg", ContentType = "image/jpeg" });
            await context.SaveChangesAsync(TestContext.CancellationToken);
        }

        (await _sut.GetAll()).Select(m => m.FileName).Should().Equal("new.jpg", "old.jpg");
        (await _sut.Count()).Should().Be(2);
        (await _sut.GetById(old.Id))!.FileName.Should().Be("old.jpg");

        await _sut.Delete(old.Id);

        (await _sut.GetById(old.Id)).Should().BeNull();
        (await _sut.Count()).Should().Be(1);
    }
}
