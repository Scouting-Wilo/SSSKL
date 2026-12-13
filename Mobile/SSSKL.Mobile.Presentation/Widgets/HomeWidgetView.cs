using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Presentation.Widgets;

/// <summary>The texts of the home-screen widget, and the pages its taps open.</summary>
/// <param name="EventTitle">The next event you said yes to; null when there is none (<see cref="EventDate"/> is null too).</param>
/// <param name="EventPath">The event's page; null without an event.</param>
public sealed record HomeWidgetContent(string Saldo, string? EventTitle, string? EventDate, string Updated, string? EventPath)
{
    public bool HasEvent => EventTitle is not null;

    /// <summary>For screen readers: the whole widget in one sentence.</summary>
    public string AccessibleText => string.Join(". ", new[]
    {
        $"{Texts.WidgetSaldo} {Saldo}",
        HasEvent ? $"{Texts.WidgetNextEvent}: {EventTitle}, {EventDate}" : Texts.WidgetNoEvent,
        Updated
    });
}

/// <summary>
/// What the home-screen widget shows for a stored snapshot (<see cref="HomeWidgetSnapshot"/>): formatted like the
/// app's pages (<see cref="Display"/>). Runs when the widget redraws, so an event that has ended meanwhile is left out.
/// </summary>
public static class HomeWidgetView
{
    /// <summary>A tap on the widget (outside the event) opens Mijn saldo.</summary>
    public const string SaldoPath = "orders/saldo";

    /// <summary>A tap on the event row without an event opens the events list.</summary>
    public const string EventsPath = "events";

    /// <summary>The widget's texts; null when signed out (it shows <see cref="Texts.WidgetSignedOut"/>).</summary>
    public static HomeWidgetContent? For(HomeWidgetSnapshot? snapshot, DateTime nowUtc)
    {
        if (snapshot is null)
        {
            return null;
        }
        var next = snapshot.NextEvent is { } e && e.EndUtc >= nowUtc ? e : null;
        return new HomeWidgetContent(
            Display.Money(snapshot.Saldo),
            next?.Title,
            next is null ? null : Display.WeekdayDateTime(next.StartUtc),
            Texts.WidgetUpdated(Display.TimeOrDayTime(snapshot.UpdatedUtc, nowUtc)),
            next?.Path);
    }
}
