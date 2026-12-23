using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using SSSKL.Mobile.Controls;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Presentation.Localization;
using Application = Microsoft.Maui.Controls.Application;

namespace SSSKL.Mobile.Views;

/// <summary>
/// The app lock's screen (Core's <see cref="AppLock"/>): on the brand colour over everything, it asks the phone
/// (Face ID, a fingerprint or the code) as soon as it shows and again with "Ontgrendelen"; "Uitloggen" is the way
/// out for someone who can't. Back does nothing. <see cref="Closed"/> completes however the page goes away.
/// </summary>
public sealed class AppLockPage : ContentPage
{
    private readonly TaskCompletionSource _closed = new();
    private readonly AppLock _appLock;
    private readonly Func<Task> _signOut;
    private bool _asking;

    public AppLockPage(AppLock appLock, Func<Task> signOut)
    {
        _appLock = appLock;
        _signOut = signOut;
        BackgroundColor = (Color)Application.Current!.Resources["Brand"];
        ReadableWidth.SetMaximum(this, 0);
        Shell.SetNavBarIsVisible(this, false);
        On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.FullScreen);

        var unlock = new Button { Text = Texts.Unlock, Style = (Style)Application.Current.Resources["PrimaryButton"] };
        unlock.Clicked += async (_, _) => await AskAsync();
        var signOutButton = new Button
        {
            Text = Texts.Logout,
            BackgroundColor = Colors.Transparent,
            TextColor = (Color)Application.Current.Resources["BrandMuted"],
        };
        signOutButton.Clicked += async (_, _) =>
        {
            // Signing out replaces the window's page; the lock stays on top until then.
            await _signOut();
            if (Navigation.ModalStack.Contains(this))
            {
                await Navigation.PopModalAsync(animated: false);
            }
            _closed.TrySetResult();
        };

        var title = new Label
        {
            Text = Texts.AppLocked, TextColor = Colors.White, FontSize = TypeScale.Title, FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        var message = new VerticalStackLayout
        {
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 480,
            Children =
            {
                new IconView { Icon = Icons.Lock, Size = 48, Color = Colors.White, HorizontalOptions = LayoutOptions.Center },
                title,
                new Label
                {
                    Text = Texts.AppLockedHint, TextColor = (Color)Application.Current.Resources["BrandMuted"],
                    HorizontalTextAlignment = TextAlignment.Center
                },
            }
        };
        var buttons = new VerticalStackLayout { Spacing = 8, MaximumWidthRequest = 480, Children = { unlock, signOutButton } };
        Grid.SetRow(buttons, 1);
        Content = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
            Padding = new Thickness(24, 16, 24, 24),
            Children = { message, buttons }
        };

        Unloaded += (_, _) => _closed.TrySetResult();
        ParentChanged += (_, _) =>
        {
            if (Parent is null)
            {
                _closed.TrySetResult();
            }
        };
    }

    public Task Closed => _closed.Task;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AskAsync();
    }

    /// <summary>Locked: back must not reveal the app.</summary>
    protected override bool OnBackButtonPressed() => true;

    private async Task AskAsync()
    {
        if (_asking)
        {
            return;
        }
        _asking = true;
        try
        {
            if (await _appLock.UnlockAsync(Texts.AppLockUnlockReason) && Navigation.ModalStack.Contains(this))
            {
                await Navigation.PopModalAsync(animated: true);
                _closed.TrySetResult();
            }
        }
        finally
        {
            _asking = false;
        }
    }
}
