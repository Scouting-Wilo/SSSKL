using System.Windows.Input;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using SSSKL.Mobile.Core.Services;
using MauiMap = Microsoft.Maui.Controls.Maps.Map;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// A still map of one place with a pin (MapKit on iOS, Google Maps on Android): no panning or zooming, so it
/// doesn't fight the page's scrolling; a tap on the map or the pin runs <see cref="Command"/> (open the maps app).
/// The map is only created for a place, so a page without one (or a phone that can't show maps) never loads the SDK.
/// </summary>
public sealed class PlaceMapView : ContentView
{
    /// <summary>How much around the place the map shows: a few streets.</summary>
    private static readonly Distance Radius = Distance.FromMeters(350);

    public static readonly BindableProperty PlaceProperty = BindableProperty.Create(
        nameof(Place), typeof(MapPlace), typeof(PlaceMapView),
        propertyChanged: (bindable, _, value) => ((PlaceMapView)bindable).Show(value as MapPlace));

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(PlaceMapView));

    public MapPlace? Place
    {
        get => (MapPlace?)GetValue(PlaceProperty);
        set => SetValue(PlaceProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    private void Show(MapPlace? place)
    {
        if (place is null)
        {
            Content = null;
            return;
        }
        var location = new Location(place.Latitude, place.Longitude);
        // A new map per place: its constructor's region applies before the native map exists, which
        // MoveToRegion on a map without a handler wouldn't. The place only changes when the event does.
        var map = new MauiMap(MapSpan.FromCenterAndRadius(location, Radius))
        {
            MapType = MapType.Street,
            IsScrollEnabled = false,
            IsZoomEnabled = false,
            IsTrafficEnabled = false,
            IsShowingUser = false
        };
        var pin = new Pin { Location = location, Label = place.Name ?? string.Empty, Type = PinType.Place };
        pin.MarkerClicked += (_, e) =>
        {
            e.HideInfoWindow = true;
            Run();
        };
        map.Pins.Add(pin);
        map.MapClicked += (_, _) => Run();
        Content = map;
    }

    private void Run()
    {
        if (Command is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
