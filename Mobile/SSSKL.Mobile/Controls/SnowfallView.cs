using System.Diagnostics;
using SSSKL.Mobile.Presentation.Motion;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// Gentle snow over its area in the Christmas season (Presentation's <see cref="Snowfall"/>). Decoration only: hidden
/// from screen readers, touches pass through, and the flakes stand still with the system's reduce-motion setting.
/// Animates only while loaded and visible.
/// </summary>
public sealed class SnowfallView : GraphicsView, IDrawable
{
    public static readonly BindableProperty FlakeColorProperty =
        BindableProperty.Create(nameof(FlakeColor), typeof(Color), typeof(SnowfallView), Colors.White);

    private readonly Snowfall _snow = new(Random.Shared);
    private readonly Stopwatch _clock = new();
    private IDispatcherTimer? _timer;
    private TimeSpan _last;

    public SnowfallView()
    {
        Drawable = this;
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

    public Color FlakeColor { get => (Color)GetValue(FlakeColorProperty); set => SetValue(FlakeColorProperty, value); }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        _snow.Resize(dirtyRect.Width, dirtyRect.Height);
        foreach (var flake in _snow.Flakes)
        {
            canvas.FillColor = FlakeColor.WithAlpha(flake.Opacity);
            canvas.FillCircle(flake.X, flake.Y, flake.Radius);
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
        _clock.Restart();
        _last = TimeSpan.Zero;
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(33);
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed;
        _snow.Step(now - _last, now);
        _last = now;
        Invalidate();
    }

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
