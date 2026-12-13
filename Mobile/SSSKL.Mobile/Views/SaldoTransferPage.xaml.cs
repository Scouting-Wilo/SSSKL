using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class SaldoTransferPage : ContentPage, INativePage
{
    private readonly SaldoTransferViewModel _viewModel;
    private bool _loaded;

    public SaldoTransferPage(SaldoTransferViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route)
    {
        Route = route;
        _viewModel.Initialize(route.UserId);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded)
        {
            _loaded = true;
            await _viewModel.LoadAsync();
        }
    }
}
