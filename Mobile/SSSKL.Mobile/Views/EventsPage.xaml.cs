
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class EventsPage : ContentPage, INativePage
{
    private readonly EventsViewModel _viewModel;

    public EventsPage(EventsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EventsViewModel.ShowsPolls))
                MainThread.BeginInvokeOnMainThread(UpdatePollItem);
        };
        UpdatePollItem();
    }

    private async void OnNewPollClicked(object? sender, EventArgs e) => await _viewModel.NewPollCommand.ExecuteAsync(null);

    private async void OnSubscribeClicked(object? sender, EventArgs e) => await _viewModel.SubscribeCalendarCommand.ExecuteAsync(null);

    /// <summary>
    /// A toolbar item can't be hidden: "Nieuwe peiling" is taken off while polls don't show (not a member, or
    /// admins switched them off), like Mijn saldo's transfer item.
    /// </summary>
    private void UpdatePollItem()
    {
        var shows = _viewModel.ShowsPolls;
        if (shows && !ToolbarItems.Contains(NewPollItem))
            ToolbarItems.Insert(0, NewPollItem);
        else if (!shows)
            ToolbarItems.Remove(NewPollItem);
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route)
    {
        Route = route;
    }

    /// <summary>
    /// Loads on the first visit, and again on every return: the SPA's form in the WebView (new, edit) may
    /// have changed what this page shows.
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
