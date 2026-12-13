using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Views;
using Android.Widget;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Widgets;
using SSSKL.Mobile.Services;

namespace SSSKL.Mobile;

/// <summary>
/// The home-screen widget: your saldo, the next event you said yes to and when the app last wrote them. It does no
/// network calls: the app writes a snapshot (Core's HomeWidgetUpdater, through Services/HomeWidget) into this
/// provider's SharedPreferences file and redraws it. A tap opens Mijn saldo, a tap on the event the event (through
/// Services/LaunchActionReceiver); signed out it asks to sign in in the app. The texts come from Presentation's
/// HomeWidgetView; colours follow the system's dark mode (Resources/values-night/widget_colors.xml).
/// </summary>
[BroadcastReceiver(Name = JavaName, Label = "@string/widget_saldo_label", Exported = true)]
[IntentFilter(["android.appwidget.action.APPWIDGET_UPDATE"])]
[MetaData("android.appwidget.provider", Resource = "@xml/saldo_widget_info")]
public sealed class SaldoWidgetProvider : AppWidgetProvider
{
    /// <summary>A fixed Java class name, so the app finds its widgets without reflection (ComponentName).</summary>
    private const string JavaName = "nl.scoutingwilo.ssskl.SaldoWidgetProvider";

    private const string PreferencesName = "ssskl_home_widget";

    /// <summary>Request codes keep the two tap intents apart (they differ only in their extras).</summary>
    private const int OpenSaldoRequest = 1;
    private const int OpenEventRequest = 2;

    /// <summary>Placed, and every updatePeriodMillis (res/xml/saldo_widget_info.xml), so an ended event drops off.</summary>
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null || appWidgetManager is null || appWidgetIds is not { Length: > 0 })
        {
            return;
        }
        appWidgetManager.UpdateAppWidget(appWidgetIds, Render(context));
    }

    /// <summary>Stores the snapshot (null: signed out, removes it) and redraws every placed widget.</summary>
    internal static void Store(IReadOnlyDictionary<string, string>? entries)
    {
        var context = Android.App.Application.Context;
        var editor = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)?.Edit();
        if (editor is null)
        {
            return;
        }
        editor.Clear();
        foreach (var (key, value) in entries ?? new Dictionary<string, string>())
        {
            editor.PutString(key, value);
        }
        // Commit, not Apply: the redraw below reads the file right away.
        editor.Commit();

        var manager = AppWidgetManager.GetInstance(context);
        var ids = manager?.GetAppWidgetIds(new ComponentName(context.PackageName!, JavaName));
        if (manager is not null && ids is { Length: > 0 })
        {
            manager.UpdateAppWidget(ids, Render(context));
        }
    }

    private static RemoteViews Render(Context context)
    {
        var preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private);
        var snapshot = HomeWidgetSnapshot.FromEntries(key => preferences?.GetString(key, null));
        var content = HomeWidgetView.For(snapshot, DateTime.UtcNow);
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_saldo);

        if (content is null)
        {
            views.SetViewVisibility(Resource.Id.widget_content, ViewStates.Gone);
            views.SetViewVisibility(Resource.Id.widget_signed_out, ViewStates.Visible);
            views.SetTextViewText(Resource.Id.widget_signed_out, Texts.WidgetSignedOut);
            views.SetContentDescription(Resource.Id.widget_root, Texts.WidgetSignedOut);
            views.SetOnClickPendingIntent(Resource.Id.widget_root, Open(context, null, OpenSaldoRequest));
            return views;
        }

        views.SetViewVisibility(Resource.Id.widget_content, ViewStates.Visible);
        views.SetViewVisibility(Resource.Id.widget_signed_out, ViewStates.Gone);
        views.SetTextViewText(Resource.Id.widget_saldo_label, Texts.WidgetSaldo);
        views.SetTextViewText(Resource.Id.widget_saldo, content.Saldo);
        views.SetTextViewText(Resource.Id.widget_updated, content.Updated);
        views.SetTextViewText(Resource.Id.widget_event_label, Texts.WidgetNextEvent);
        views.SetTextViewText(Resource.Id.widget_event_title, content.EventTitle ?? Texts.WidgetNoEvent);
        views.SetTextViewText(Resource.Id.widget_event_date, content.EventDate ?? "");
        views.SetViewVisibility(Resource.Id.widget_event_date, content.HasEvent ? ViewStates.Visible : ViewStates.Gone);
        views.SetContentDescription(Resource.Id.widget_root, content.AccessibleText);
        views.SetOnClickPendingIntent(Resource.Id.widget_root, Open(context, HomeWidgetView.SaldoPath, OpenSaldoRequest));
        // The event row opens the event (or the events list when there is none).
        views.SetOnClickPendingIntent(Resource.Id.widget_event, Open(context, content.EventPath ?? HomeWidgetView.EventsPath, OpenEventRequest));
        return views;
    }

    private static PendingIntent? Open(Context context, string? path, int requestCode) =>
        PendingIntent.GetActivity(context, requestCode, LaunchActionReceiver.OpenIntent(context, path),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
}
