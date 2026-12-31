using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.Shapes;
using SSSKL.Mobile.Controls;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Web;
using Application = Microsoft.Maui.Controls.Application;
using Grid = Microsoft.Maui.Controls.Grid;
using Label = Microsoft.Maui.Controls.Label;

namespace SSSKL.Mobile.Views;

/// <summary>
/// A kiosk's screensaver: the SPA's live display (leaderboard, latest orders, events) full screen, opened by Kassa
/// after a few idle minutes. <c>?screensaver=1</c> makes the SPA draw its retro SSSKL logo bouncing over it, like the
/// website's kiosk screensaver. A transparent layer on top takes every tap, so the display itself is never operated;
/// the first tap closes the page and Kassa is back. <see cref="Closed"/> completes however the page goes away.
/// </summary>
public sealed class ScreensaverPage : ContentPage
{
    private readonly TaskCompletionSource _closed = new();
    private readonly WebNavigationPolicy _policy;
    private bool _closing;

    public ScreensaverPage(AppEndpoints endpoints, WebNavigationPolicy policy)
    {
        _policy = policy;
        BackgroundColor = (Color)Application.Current!.Resources["PageDark"];
        ReadableWidth.SetMaximum(this, 0);
        Shell.SetNavBarIsVisible(this, false);
        On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.FullScreen);
        On<iOS>().SetPrefersHomeIndicatorAutoHidden(true);
        On<iOS>().SetPrefersStatusBarHidden(StatusBarHiddenMode.True);

        var webView = new SssklWebView
        {
            Source = new UrlWebViewSource { Url = endpoints.WebUrl("/leaderboard/livedisplay?screensaver=1").ToString() },
            BackgroundColor = BackgroundColor,
            InputTransparent = true
        };
        webView.Navigating += OnNavigating;

        // Takes every tap (a transparent colour, not null: a view without a background gets no touches on Android).
        var tapLayer = new Grid { BackgroundColor = Colors.Transparent };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await CloseAsync();
        tapLayer.GestureRecognizers.Add(tap);
        SemanticProperties.SetDescription(tapLayer, Texts.KioskTapToOrder);

        var hint = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 24 },
            StrokeThickness = 0,
            Padding = new Thickness(24, 12),
            Margin = new Thickness(0, 0, 0, 32),
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.7),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
            InputTransparent = true,
            Content = new Label
            {
                Text = Texts.KioskTapToOrder,
                TextColor = Colors.White,
                FontAttributes = FontAttributes.Bold,
                FontSize = TypeScale.Title
            }
        };

        Content = new Grid { Children = { webView, hint, tapLayer } };

        // The page can also go away without CloseAsync, e.g. when sign-out replaces the window's root page.
        Unloaded += (_, _) => _closed.TrySetResult();
        ParentChanged += (_, _) =>
        {
            if (Parent is null)
            {
                _closed.TrySetResult();
            }
        };
    }

    /// <summary>Completes when the screensaver is tapped away or removed in any other way.</summary>
    public Task Closed => _closed.Task;

    /// <summary>The display stays on its own page: links and ssskl-app:// hand-overs are ignored.</summary>
    private void OnNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (_policy.Decide(e.Url).Kind != WebNavigationKind.Allow)
        {
            e.Cancel = true;
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    public async Task CloseAsync()
    {
        // Idempotent: a second tap during the pop must not pop Kassa's modal parent.
        if (_closed.Task.IsCompleted || _closing)
        {
            return;
        }
        _closing = true;
        try
        {
            if (Navigation.ModalStack.Contains(this))
            {
                await Navigation.PopModalAsync(animated: true);
            }
        }
        finally
        {
            _closed.TrySetResult();
        }
    }
}
