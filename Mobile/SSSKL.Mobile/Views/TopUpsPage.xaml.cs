using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class TopUpsPage : ContentPage
{
    private readonly TopUpsViewModel _viewModel;

    public TopUpsPage(TopUpsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Every time: coming back from "Saldo overmaken" shows the new saldo.
        await _viewModel.LoadAsync();
    }
}
