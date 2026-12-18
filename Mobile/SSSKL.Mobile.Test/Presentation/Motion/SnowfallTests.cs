using AwesomeAssertions;
using SSSKL.Mobile.Presentation.Motion;

namespace SSSKL.Mobile.Test.Presentation.Motion;

[TestClass]
public class SnowfallTests
{
    [TestMethod]
    public void FlakeCount_FollowsTheAreaLikeTheSpa()
    {
        Snowfall.FlakeCount(390, 844).Should().Be(20);
        Snowfall.FlakeCount(1920, 1080).Should().Be(124);
        Snowfall.FlakeCount(3840, 2160, 2).Should().Be(Snowfall.MaxFlakes);
        Snowfall.FlakeCount(0, 0).Should().Be(0);
    }

    [TestMethod]
    public void Resize_FillsTheAreaOnce()
    {
        var sut = new Snowfall(new Random(1));

        sut.Resize(390, 844);
        var first = sut.Flakes[0];
        sut.Resize(390, 844);

        sut.Flakes.Should().HaveCount(20);
        sut.Flakes[0].Should().BeSameAs(first);
        sut.Flakes.Should().OnlyContain(f => f.Y >= 0 && f.Y <= 844 && f.X >= 0 && f.X <= 390 && f.Radius >= 1 && f.Radius <= 3.5f);
    }

    [TestMethod]
    public void Step_MovesFlakesDownAndBringsThemBackAtTheTop()
    {
        var sut = new Snowfall(new Random(2));
        sut.Resize(390, 844);
        var before = sut.Flakes.Select(f => f.Y).ToArray();

        sut.Step(TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(1));

        sut.Flakes.Select(f => f.Y).Zip(before).Should().OnlyContain(pair => pair.First > pair.Second);

        for (var i = 0; i < 1000; i++)
        {
            sut.Step(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(i));
        }
        sut.Flakes.Should().OnlyContain(f => f.Y <= 844 + f.Radius && f.X >= -f.Radius && f.X <= 390 + f.Radius);
    }

    [TestMethod]
    public void Step_CapsALongPause()
    {
        var sut = new Snowfall(new Random(3));
        sut.Resize(100, 10_000);
        var flake = sut.Flakes[0];
        var y = flake.Y;

        sut.Step(TimeSpan.FromMinutes(5), TimeSpan.Zero);

        (flake.Y - y).Should().BeLessThanOrEqualTo(flake.Speed * 0.1f + 0.001f);
    }
}
