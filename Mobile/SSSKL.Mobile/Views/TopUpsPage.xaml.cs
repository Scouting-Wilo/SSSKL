
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class TopUpsPage : ContentPage
{
    private readonly TopUpsViewModel _viewModel;
    private readonly IAppNavigator _navigator;

    public TopUpsPage(TopUpsViewModel viewModel, IAppNavigator navigator)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _navigator = navigator;
    }

    // "Saldo overmaken": a pushed page; when you come back the saldo and top-ups reload.
    private async void OnTransferClicked(object? sender, EventArgs e) => await _navigator.OpenAsync(NativeRoutes.SaldoTransferPath);

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Every time: coming back from "Saldo overmaken" shows the new saldo.
        await _viewModel.LoadAsync();
    }
}
