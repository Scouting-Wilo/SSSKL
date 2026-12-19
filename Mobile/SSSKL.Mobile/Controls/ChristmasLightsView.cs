using System.Diagnostics;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// A string of Christmas lights across its width, like the SPA's header (festive-lights.component.ts): a looping wire
/// with a bulb at the bottom of each loop, twinkling slowly. Decoration only: hidden from screen readers, touches pass
/// through, and no twinkling with the system's reduce-motion setting.
/// </summary>
public sealed class ChristmasLightsView : GraphicsView, IDrawable
{
    private const float Spacing = 28;
    private const float TwinkleSeconds = 2.4f;

    private static readonly Color[] BulbColors =
    [
        Color.FromArgb("#EF4444"),
        Color.FromArgb("#FACC15"),
        Color.FromArgb("#22C55E"),
        Color.FromArgb("#3B82F6")
    ];

    private readonly Stopwatch _clock = new();
    private IDispatcherTimer? _timer;

    public ChristmasLightsView()
    {
        Drawable = this;
        HeightRequest = 22;
        InputTransparent = true;
        BackgroundColor = Colors.Transparent;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) => Stop();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsVisible))
            {
                UpdateTimer();
            }
        };
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var time = (float)_clock.Elapsed.TotalSeconds;

        var wire = new PathF();
        wire.MoveTo(0, 2);
        for (var x = 0f; x < dirtyRect.Width; x += Spacing)
        {
            wire.QuadTo(x + Spacing / 2, 12, x + Spacing, 2);
        }
        canvas.StrokeColor = dark ? Color.FromArgb("#52525B") : Color.FromArgb("#A1A1AA");
        canvas.StrokeSize = 1.25f;
        canvas.DrawPath(wire);

        var index = 0;
        for (var x = Spacing / 2; x < dirtyRect.Width + Spacing; x += Spacing, index++)
        {
            // The cap, then the glass; each colour twinkles a quarter of a cycle after the one before.
            canvas.FillColor = Color.FromArgb("#71717A");
            canvas.FillRoundedRectangle(x - 3, 6, 6, 4, 1);

            var phase = (time / TwinkleSeconds + index % 4 * 0.25f) * MathF.PI * 2;
            var glow = _timer is null ? 1f : 0.725f + 0.275f * MathF.Cos(phase);
            var color = BulbColors[index % BulbColors.Length];
            canvas.SaveState();
            canvas.FillColor = color.WithAlpha(glow);
            canvas.SetShadow(SizeF.Zero, 6 * glow, color.WithAlpha(glow));
            canvas.FillEllipse(x - 4, 9, 8, 11);
            canvas.RestoreState();
        }
    }

    private void UpdateTimer()
    {
        if (!IsVisible || !IsLoaded || ReducedMotion.IsOn)
        {
            Stop();
            Invalidate();
            return;
        }
        if (_timer is not null)
        {
            return;
        }
        _clock.Start();
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e) => Invalidate();

    private void Stop()
    {
        if (_timer is null)
        {
            return;
        }
        _timer.Stop();
        _timer.Tick -= OnTick;
        _timer = null;
        _clock.Stop();
    }
}
