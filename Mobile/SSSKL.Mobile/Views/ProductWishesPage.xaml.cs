using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class ProductWishesPage : ContentPage, INativePage
{
    private readonly ProductWishesViewModel _viewModel;
    private bool _loaded;

    public ProductWishesPage(ProductWishesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route) => Route = route;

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
