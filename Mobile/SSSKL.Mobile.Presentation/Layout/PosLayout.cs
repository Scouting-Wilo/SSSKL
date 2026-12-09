namespace SSSKL.Mobile.Presentation.Layout;

/// <summary>How the Kassa page arranges its products, people and pay panel.</summary>
public enum PosLayoutMode
{
    /// <summary>A phone: products above people, the pay panel docked at the bottom.</summary>
    Compact,

    /// <summary>A tablet in portrait: products and people side by side, the pay panel docked at the bottom.</summary>
    Split,

    /// <summary>
    /// A tablet in landscape (or a phone in landscape): products, people and the pay panel in three columns, so the
    /// pay panel takes no height from the lists. Like the SPA's Kassa from its lg breakpoint.
    /// </summary>
    Wide
}

/// <summary>
/// Picks the Kassa layout for the page size. A kiosk tablet at the bar has room for far more than a phone's single
/// column, so the page uses the whole width instead of the readable width other native pages keep.
/// </summary>
public static class PosLayout
{
    /// <summary>From this width products and people sit side by side.</summary>
    public const double SplitMinWidth = 640;

    /// <summary>From this width the pay panel moves to a column on the right.</summary>
    public const double WideMinWidth = 900;

    /// <summary>A landscape screen at least this wide gets the pay panel on the side too: its height is scarce.</summary>
    public const double LandscapeWideMinWidth = 700;

    /// <summary>Width of the pay panel column in <see cref="PosLayoutMode.Wide"/>.</summary>
    public const double PayPanelWidth = 360;

    /// <summary>The narrowest a product tile gets before the grid drops a column.</summary>
    public const double MinProductTileWidth = 150;

    public static PosLayoutMode For(double width, double height)
    {
        if (double.IsNaN(width) || width <= 0)
        {
            return PosLayoutMode.Compact;
        }
        var landscape = !double.IsNaN(height) && height > 0 && width > height;
        if (width >= WideMinWidth || (landscape && width >= LandscapeWideMinWidth))
        {
            return PosLayoutMode.Wide;
        }
        return width >= SplitMinWidth ? PosLayoutMode.Split : PosLayoutMode.Compact;
    }

    /// <summary>How many product tiles fit next to each other in a column this wide (at least 2, at most 4).</summary>
    public static int ProductColumns(double columnWidth)
    {
        if (double.IsNaN(columnWidth) || columnWidth <= 0)
        {
            return 2;
        }
        return Math.Clamp((int)(columnWidth / MinProductTileWidth), 2, 4);
    }
}
