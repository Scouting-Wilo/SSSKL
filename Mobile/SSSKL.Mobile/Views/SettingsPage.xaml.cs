
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>Native settings, opened from "Meer" and from the profile. A new page per visit.</summary>
public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        viewModel.AppVersion = AppInfo.Current.VersionString;
        BindingContext = _viewModel = viewModel;
    }

    /// <summary>Reload on every visit: the e-mail or 2FA status may have changed in the web settings.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Window is { } window)
        {
            window.Resumed += OnResumed;
        }
        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        if (Window is { } window)
        {
            window.Resumed -= OnResumed;
        }
        base.OnDisappearing();
    }

    /// <summary>Back from the system settings: notifications may have been turned on or off there.</summary>
    private async void OnResumed(object? sender, EventArgs e) => await _viewModel.RefreshPermissionAsync();
}
