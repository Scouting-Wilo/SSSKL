using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

/// <summary>
/// The admins' top-up sheet (a page sheet on iOS, so it can be swiped down). <see cref="Result"/> completes when it
/// is gone: true when a top-up was booked.
/// </summary>
public partial class AdminTopUpPage : ContentPage
{
    private readonly AdminTopUpViewModel _viewModel;
    private readonly TaskCompletionSource<bool> _result = new();
    private bool _booked;
    private bool _closing;

    public AdminTopUpPage(AdminTopUpViewModel viewModel)
    {
        InitializeComponent();
        On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.PageSheet);
        BindingContext = _viewModel = viewModel;
        _viewModel.Completed += OnCompleted;
    }

    public Task<bool> Result => _result.Task;

    public void Prepare(TopUpTarget target) => _viewModel.Prepare(target);

    protected override void OnAppearing()
    {
        base.OnAppearing();
        AmountEntry.Focus();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (!Navigation.ModalStack.Contains(this))
        {
            _viewModel.Completed -= OnCompleted;
            _result.TrySetResult(_booked);
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private async void OnCompleted(object? sender, bool booked)
    {
        _booked |= booked;
        await MainThread.InvokeOnMainThreadAsync(CloseAsync);
    }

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
