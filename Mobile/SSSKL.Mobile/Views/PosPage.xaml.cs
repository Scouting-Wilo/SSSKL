using System.ComponentModel;
using Microsoft.Maui.Controls.Shapes;
using FlexBasis = Microsoft.Maui.Layouts.FlexBasis;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Presentation.Layout;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Views;

public partial class PosPage : ContentPage
{
    private readonly PosViewModel _viewModel;
    private readonly TodayStripViewModel _today;
    private bool _loaded;
    private bool _visible;
    private PosLayoutMode? _layout;
    /// <summary>Product tiles per row; every tile's FlexLayout.Basis follows it.</summary>
    private int _productColumns = 2;
    /// <summary>The queue sheet while it shows: Kassa stays active (and keeps following the queue) behind it.</summary>
    private OrderQueuePage? _queueSheet;

    private readonly FestivePreference _festive;

    public PosPage(PosViewModel viewModel, TodayStripViewModel today, FestivePreference festive)
    {
        InitializeComponent();
        _festive = festive;
        BindingContext = _viewModel = viewModel;
        TodayStrip.BindingContext = _today = today;
        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.ResetForNextPerson += OnResetForNextPerson;
        _viewModel.QueueRequested += OnQueueRequested;
        _viewModel.ConnectionRestored += OnConnectionRestored;
        SizeChanged += (_, _) => ApplyLayout(PosLayout.For(Width, Height));
    }

    /// <summary>
    /// Moves the product list, the people list and the pay panel for the page size (see <see cref="PosLayout"/>),
    /// so a tablet uses its width instead of a phone's single column.
    /// </summary>
    private void ApplyLayout(PosLayoutMode mode)
    {
        if (_layout == mode)
        {
            return;
        }
        _layout = mode;
        var sideBySide = mode != PosLayoutMode.Compact;

        ListsGrid.ColumnDefinitions = sideBySide
            ? new ColumnDefinitionCollection(new ColumnDefinition(new GridLength(3, GridUnitType.Star)), new ColumnDefinition(new GridLength(2, GridUnitType.Star)))
            : new ColumnDefinitionCollection(new ColumnDefinition(GridLength.Star));
        Grid.SetRow(PeopleSection, sideBySide ? 0 : 1);
        Grid.SetColumn(PeopleSection, sideBySide ? 1 : 0);

        if (mode == PosLayoutMode.Wide)
        {
            // Lists on the left, the pay panel as a card in a column on the right, at the top.
            Grid.SetRowSpan(ListsView, 2);
            Grid.SetColumnSpan(ListsView, 1);
            Grid.SetRow(PayPanel, 0);
            Grid.SetRowSpan(PayPanel, 2);
            Grid.SetColumn(PayPanel, 1);
            Grid.SetColumnSpan(PayPanel, 1);
            PayPanel.WidthRequest = PosLayout.PayPanelWidth;
            PayPanel.VerticalOptions = LayoutOptions.Start;
            PayPanel.Margin = new Thickness(0, 16, 16, 16);
            PayPanel.StrokeShape = new RoundRectangle { CornerRadius = 16 };
            PayPanel.Shadow = new Shadow { Brush = new SolidColorBrush(Colors.Black), Opacity = 0.12f, Radius = 12, Offset = new Point(0, 2) };
            PayContent.WidthRequest = -1;
            PayContent.HorizontalOptions = LayoutOptions.Fill;
        }
        else
        {
            // Docked at the bottom; on a tablet its controls keep a phone's width in the middle.
            Grid.SetRowSpan(ListsView, 1);
            Grid.SetColumnSpan(ListsView, 2);
            Grid.SetRow(PayPanel, 1);
            Grid.SetRowSpan(PayPanel, 1);
            Grid.SetColumn(PayPanel, 0);
            Grid.SetColumnSpan(PayPanel, 2);
            PayPanel.WidthRequest = -1;
            PayPanel.VerticalOptions = LayoutOptions.Fill;
            PayPanel.Margin = new Thickness(0);
            PayPanel.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16, 16, 0, 0) };
            PayPanel.Shadow = new Shadow { Brush = new SolidColorBrush(Colors.Black), Opacity = 0.15f, Radius = 12, Offset = new Point(0, -2) };
            PayContent.WidthRequest = mode == PosLayoutMode.Split ? PosLayout.PayPanelWidth * 1.5 : -1;
            PayContent.HorizontalOptions = mode == PosLayoutMode.Split ? LayoutOptions.Center : LayoutOptions.Fill;
        }
    }

    private void OnProductTilesSizeChanged(object? sender, EventArgs e)
    {
        var columns = PosLayout.ProductColumns(ProductTiles.Width);
        if (columns == _productColumns)
        {
            return;
        }
        _productColumns = columns;
        foreach (var tile in ProductTiles.Children.OfType<BindableObject>())
        {
            FlexLayout.SetBasis(tile, TileBasis);
        }
    }

    private void OnProductTileAdded(object? sender, ElementEventArgs e) => FlexLayout.SetBasis(e.Element, TileBasis);

    private FlexBasis TileBasis => new(1f / _productColumns, true);

    /// <summary>Kiosk: the selection was cleared for the next person, so show the lists from the top.</summary>
    private async void OnResetForNextPerson(object? sender, EventArgs e)
    {
        await MainThread.InvokeOnMainThreadAsync(() => Scroller.ScrollToAsync(0, 0, animated: true));
    }

    /// <summary>The queue indicator was tapped: the queue sheet, over Kassa (which stays active behind it).</summary>
    private async void OnQueueRequested(object? sender, EventArgs e)
    {
        if (_queueSheet is not null)
        {
            return;
        }
        var sheet = _queueSheet = new OrderQueuePage(_viewModel);
        sheet.Closed += (_, _) => _queueSheet = null;
        await Navigation.PushModalAsync(sheet, animated: true);
    }

    /// <summary>The connection is back while Kassa shows its last loaded data: load it fresh.</summary>
    private void OnConnectionRestored(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_viewModel.LoadCommand.CanExecute(null))
            {
                _viewModel.LoadCommand.Execute(null);
            }
        });

    /// <summary>Scrolling through the lists counts as using the kiosk.</summary>
    private void OnScrolled(object? sender, ScrolledEventArgs e) => _viewModel.NoteActivity();

    /// <summary>A kiosk tablet keeps its screen on while Kassa shows.</summary>
    private void UpdateKeepScreenOn() => DeviceDisplay.Current.KeepScreenOn = _visible && _viewModel.IsKiosk;

    private async void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PosViewModel.CanSplit):
                await FadeSplitAsync();
                break;
            case nameof(PosViewModel.ShowOrderPlaced):
                await FadeOrderPlacedAsync();
                break;
            case nameof(PosViewModel.IsKiosk):
                UpdateKeepScreenOn();
                break;
        }
    }

    /// <summary>The order confirmation fades in over the pay panel, its check pops; it fades out again.</summary>
    private async Task FadeOrderPlacedAsync()
    {
        var show = _viewModel.ShowOrderPlaced;
        OrderPlacedPanel.InputTransparent = !show;
        AutomationProperties.SetIsInAccessibleTree(OrderPlacedPanel, show);
        OrderPlacedPanel.CancelAnimations();
        OrderPlacedBadge.CancelAnimations();
        if (!show)
        {
            await OrderPlacedPanel.FadeToAsync(0, 200, Easing.CubicIn);
            return;
        }
        OrderPlacedBadge.Scale = 0.6;
        SemanticScreenReader.Announce($"{_viewModel.OrderPlacedTitle} {_viewModel.OrderPlacedDetail}");
        await Task.WhenAll(
            OrderPlacedPanel.FadeToAsync(1, 160, Easing.CubicOut),
            OrderPlacedBadge.ScaleToAsync(1, 320, Easing.SpringOut));
    }

    /// <summary>Fades the split toggle in or out instead of showing/hiding it, so the order bar never changes height.</summary>
    private async Task FadeSplitAsync()
    {
        var canSplit = _viewModel.CanSplit;
        SplitPanel.InputTransparent = !canSplit;
        AutomationProperties.SetIsInAccessibleTree(SplitPanel, canSplit);
        SplitPanel.CancelAnimations();
        await SplitPanel.FadeToAsync(canSplit ? 1 : 0, 150, Easing.CubicOut);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        _festive.Changed += OnFestiveChanged;
        UpdateLights();
        UpdateKeepScreenOn();
        _viewModel.Activate();
        // Every time Kassa shows: an RSVP or poll answer elsewhere, or a new day, changes the strip.
        _ = _today.LoadAsync();
        if (!_loaded)
        {
            _loaded = true;
            await _viewModel.LoadAsync();
        }
    }

    private void OnFestiveChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(UpdateLights);

    /// <summary>The lights in the Christmas season, with the lists moved down so the bulbs don't cover the first heading.</summary>
    private void UpdateLights()
    {
        Lights.IsVisible = _festive.IsOn;
        ListsGrid.Padding = _festive.IsOn ? new Thickness(16, 26, 16, 16) : new Thickness(16);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _festive.Changed -= OnFestiveChanged;
        if (_queueSheet is not null)
        {
            return;
        }
        _visible = false;
        UpdateKeepScreenOn();
        _viewModel.Deactivate();
    }
}
