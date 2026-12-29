namespace SSSKL.Mobile.Controls;

/// <summary>
/// Scrolls a <see cref="CollectionView"/> to its very top, header included. <see cref="ItemsView.ScrollTo(int, int, ScrollToPosition, bool)"/>
/// only reaches the first item, which leaves a header above the screen.
/// </summary>
public static class ListScroll
{
    /// <summary>
    /// After the list was filled: on Android the RecyclerView anchors on the first inserted row when a list that
    /// was empty fills up, which scrolls the header (Mijn saldo's saldo card and buttons) out of view.
    /// </summary>
    public static void ScrollToTop(CollectionView list) =>
        // After the layout pass that placed the new rows, or it is undone by the anchoring.
        list.Dispatcher.Dispatch(() =>
        {
#if ANDROID
            if (list.Handler?.PlatformView is AndroidX.RecyclerView.Widget.RecyclerView recycler)
            {
                // Adapter position 0 is the header.
                recycler.ScrollToPosition(0);
            }
#elif IOS || MACCATALYST
            if (list.Handler?.PlatformView is UIKit.UIView view && Find(view) is { } collection)
            {
                collection.SetContentOffset(new CoreGraphics.CGPoint(0, -collection.AdjustedContentInset.Top), false);
            }
#endif
        });

#if IOS || MACCATALYST
    private static UIKit.UICollectionView? Find(UIKit.UIView view)
    {
        if (view is UIKit.UICollectionView collection)
        {
            return collection;
        }
        foreach (var child in view.Subviews)
        {
            if (Find(child) is { } found)
            {
                return found;
            }
        }
        return null;
    }
#endif
}
