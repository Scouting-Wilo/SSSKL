using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class DiscoverPage : ContentPage, INativePage
{
    private readonly DiscoverViewModel _viewModel;
    private bool _loaded;

    public DiscoverPage(DiscoverViewModel viewModel)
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
        else
        {
            // Back from a step's page (passkey, profile, events): tick what was done there.
            await _viewModel.RefreshOnboardingAsync();
        }
    }
}
