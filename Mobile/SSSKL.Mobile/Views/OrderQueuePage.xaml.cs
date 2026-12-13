using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>
/// Kassa's queue sheet (a page sheet on iOS, so it can be swiped down): the queued orders with "Nu versturen", and
/// per order "Opnieuw versturen" (refused or too old) and "Verwijderen". Shares <see cref="PosViewModel"/>.
/// </summary>
public partial class OrderQueuePage : ContentPage
{
    private bool _closing;

    public OrderQueuePage(PosViewModel viewModel)
    {
        InitializeComponent();
        On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.PageSheet);
        BindingContext = viewModel;
    }

    /// <summary>Raised when the sheet is gone (closed, or swiped down on iOS).</summary>
    public event EventHandler? Closed;

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (!Navigation.ModalStack.Contains(this))
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await CloseAsync();

    private async Task CloseAsync()
    {
        if (_closing || !Navigation.ModalStack.Contains(this))
        {
            return;
        }
        _closing = true;
        await Navigation.PopModalAsync(animated: true);
    }
}
