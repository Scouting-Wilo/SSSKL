using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>The event form (events/new, events/{id}/edit).</summary>
public partial class EventEditPage : ContentPage, INativePage
{
    private readonly EventEditViewModel _viewModel;

    public EventEditPage(EventEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        // Going back asks first when something changed (the view model decides).
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior { Command = viewModel.CloseCommand });
    }

    protected override bool OnBackButtonPressed()
    {
        _viewModel.CloseCommand.Execute(null);
        return true;
    }

    public NativeRoute? Route { get; private set; }

    public void Prepare(NativeRoute route)
    {
        Route = route;
        _viewModel.Initialize(Guid.TryParse(route.Id, out var id) ? id : null,
            Guid.TryParse(route.PollId, out var pollId) ? pollId : null);
    }

    /// <summary>Loads once: coming back from a date picker or the keyboard must not reset what was typed.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
