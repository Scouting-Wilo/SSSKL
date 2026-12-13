using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>A date poll (events/polls/{id}).</summary>
public partial class EventPollDetailPage : ContentPage, INativePage
{
    private readonly EventPollDetailViewModel _viewModel;

    public EventPollDetailPage(EventPollDetailViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route)
    {
        Route = route;
        _viewModel.Initialize(Guid.TryParse(route.Id, out var id) ? id : Guid.Empty);
    }

    /// <summary>
    /// Loads on the first visit, and again on every return: the SPA's poll form and the event form may have
    /// changed what this page shows.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_viewModel.IsLoading)
        {
            await _viewModel.LoadAsync();
        }
    }
}
