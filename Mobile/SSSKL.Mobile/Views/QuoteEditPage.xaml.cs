using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>The quote form (quotes?new, quotes?edit=&lt;id&gt;).</summary>
public partial class QuoteEditPage : ContentPage, INativePage
{
    private readonly QuoteEditViewModel _viewModel;

    public QuoteEditPage(QuoteEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route)
    {
        Route = route;
        _viewModel.Initialize(Guid.TryParse(route.Id, out var id) ? id : null);
    }

    /// <summary>Loads once: coming back from the date picker or the keyboard must not reset what was typed.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
