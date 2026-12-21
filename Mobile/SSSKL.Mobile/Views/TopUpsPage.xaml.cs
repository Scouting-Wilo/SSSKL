
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class TopUpsPage : ContentPage
{
    private readonly TopUpsViewModel _viewModel;
    private readonly IAppNavigator _navigator;
    private readonly CurrentUserService _currentUser;

    public TopUpsPage(TopUpsViewModel viewModel, IAppNavigator navigator, CurrentUserService currentUser)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _navigator = navigator;
        _currentUser = currentUser;
    }

    // "Saldo overmaken": a pushed page; when you come back the saldo and top-ups reload.
    private async void OnTransferClicked(object? sender, EventArgs e) => await _navigator.OpenAsync(NativeRoutes.SaldoTransferPath);

    /// <summary>A toolbar item can't be hidden: it is taken off while admins switched transfers off.</summary>
    private void UpdateTransferItem()
    {
        var shows = _currentUser.IsFeatureEnabled(AppFeatures.SaldoTransfers);
        if (shows && !ToolbarItems.Contains(TransferItem))
        {
            ToolbarItems.Add(TransferItem);
        }
        else if (!shows)
        {
            ToolbarItems.Remove(TransferItem);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        UpdateTransferItem();
        // Every time: coming back from "Saldo overmaken" shows the new saldo.
        await _viewModel.LoadAsync();
    }
}
