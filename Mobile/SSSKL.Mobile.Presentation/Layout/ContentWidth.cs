namespace SSSKL.Mobile.Presentation.Layout;

/// <summary>
/// Native pages are laid out for phones. On a wide screen (a tablet, a phone in landscape) their content keeps a
/// readable width and is centred; the page background fills the rest.
/// </summary>
public static class ContentWidth
{
    /// <summary>The widest a native page's content gets, in device-independent units.</summary>
    public const double Maximum = 640;

    /// <summary>The space left and right of the content on a page this wide (0 when it fits).</summary>
    public static double SideInset(double pageWidth, double maximum = Maximum)
    {
        if (maximum <= 0 || double.IsNaN(pageWidth) || pageWidth <= maximum)
        {
            return 0;
        }
        // Whole units, so the content doesn't land on half pixels and blur.
        return Math.Floor((pageWidth - maximum) / 2);
    }
}
