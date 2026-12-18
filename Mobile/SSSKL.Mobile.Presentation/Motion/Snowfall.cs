namespace SSSKL.Mobile.Presentation.Motion;

/// <summary>One snowflake: position and size in device-independent units, opacity 0–1.</summary>
public sealed class Snowflake
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Radius { get; set; }
    public float Speed { get; set; }
    public float Drift { get; set; }
    public float Phase { get; set; }
    public float Opacity { get; set; }
}

/// <summary>
/// The snow the app shows in the Christmas season (Controls/SnowfallView draws it), like the SPA's snowfall
/// component: the number of flakes follows the area, bigger flakes fall faster, flakes sway and wrap around.
/// </summary>
public sealed class Snowfall(Random random)
{
    /// <summary>Flakes per 100,000 square units, like the SPA.</summary>
    public const double Density = 6;
    public const int MaxFlakes = 220;
    /// <summary>Longest step, so a page that was paused doesn't jump.</summary>
    public static readonly TimeSpan MaxStep = TimeSpan.FromMilliseconds(100);

    private readonly List<Snowflake> _flakes = [];

    public IReadOnlyList<Snowflake> Flakes => _flakes;
    public float Width { get; private set; }
    public float Height { get; private set; }

    public static int FlakeCount(double width, double height, double density = 1) =>
        Math.Max(0, Math.Min(MaxFlakes, (int)Math.Round(width * height / 100_000 * Density * density)));

    /// <summary>Fills a new area with flakes at random heights; a size the snow already has keeps its flakes.</summary>
    public void Resize(float width, float height, double density = 1)
    {
        // Sizes come from layout in fractions of a unit; under half a unit is the same size.
        if (MathF.Abs(width - Width) < 0.5f && MathF.Abs(height - Height) < 0.5f)
        {
            return;
        }
        Width = width;
        Height = height;
        _flakes.Clear();
        var count = FlakeCount(width, height, density);
        for (var i = 0; i < count; i++)
        {
            _flakes.Add(Create(Next(0, height)));
        }
    }

    /// <summary>Moves every flake on by <paramref name="elapsed"/>; <paramref name="time"/> drives the sway.</summary>
    public void Step(TimeSpan elapsed, TimeSpan time)
    {
        var seconds = (float)Math.Min(elapsed.TotalSeconds, MaxStep.TotalSeconds);
        var t = (float)time.TotalSeconds;
        foreach (var flake in _flakes)
        {
            flake.Y += flake.Speed * seconds;
            flake.X += MathF.Sin(t * 0.6f + flake.Phase) * flake.Drift * seconds;
            if (flake.Y - flake.Radius > Height)
            {
                var fresh = Create(-flake.Radius);
                flake.X = fresh.X;
                flake.Y = fresh.Y;
                flake.Radius = fresh.Radius;
                flake.Speed = fresh.Speed;
                flake.Drift = fresh.Drift;
                flake.Phase = fresh.Phase;
                flake.Opacity = fresh.Opacity;
            }
            if (flake.X < -flake.Radius)
            {
                flake.X += Width;
            }
            else if (flake.X > Width + flake.Radius)
            {
                flake.X -= Width;
            }
        }
    }

    private Snowflake Create(float y)
    {
        var radius = Next(1, 3.5f);
        return new Snowflake
        {
            X = Next(0, Width),
            Y = y,
            Radius = radius,
            Speed = 15 + radius * 12 + Next(0, 10),
            Drift = Next(8, 26),
            Phase = Next(0, MathF.PI * 2),
            Opacity = Next(0.45f, 0.9f)
        };
    }

    private float Next(float min, float max) => min + (float)random.NextDouble() * (max - min);
}
