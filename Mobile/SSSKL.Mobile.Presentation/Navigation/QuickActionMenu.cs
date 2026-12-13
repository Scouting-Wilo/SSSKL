using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.Navigation;

/// <summary>
/// The app icon's quick actions (long-press; Android shortcuts, iOS home screen quick actions), set while signed in.
/// At most four: iOS shows four and most Android launchers four or five.
/// </summary>
public static class QuickActionMenu
{
    public static IReadOnlyList<QuickAction> Items { get; } =
    [
        new("pos", Texts.TabPos, Icons.TabPos, "pos"),
        new("saldo", Texts.MySaldoPage, Icons.Wallet, "orders/saldo"),
        new("events", Texts.Events, Icons.Calendar, "events"),
        new("chooser", Texts.Chooser, Icons.HandFinger, NativeRoutes.ChooserPath),
    ];
}
