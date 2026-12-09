using SSSKL.Mobile.Presentation.Layout;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// Keeps a page's content at most <see cref="ContentWidth.Maximum"/> wide and centred, by padding the page left
/// and right on wide screens (tablets, landscape). The implicit ContentPage style turns it on for every page;
/// a page that should fill the screen (the SPA, the finger chooser) sets <c>ReadableWidth.Maximum="0"</c>.
/// </summary>
public static class ReadableWidth
{
    public static readonly BindableProperty MaximumProperty = BindableProperty.CreateAttached(
        "Maximum", typeof(double), typeof(ReadableWidth), 0d, propertyChanged: OnMaximumChanged);

    public static double GetMaximum(BindableObject page) => (double)page.GetValue(MaximumProperty);
    public static void SetMaximum(BindableObject page, double value) => page.SetValue(MaximumProperty, value);

    private static void OnMaximumChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not Page page)
        {
            return;
        }
        page.SizeChanged -= OnSizeChanged;
        if ((double)newValue > 0)
        {
            page.SizeChanged += OnSizeChanged;
        }
        Apply(page);
    }

    private static void OnSizeChanged(object? sender, EventArgs e)
    {
        if (sender is Page page)
        {
            Apply(page);
        }
    }

    private static void Apply(Page page)
    {
        var inset = ContentWidth.SideInset(page.Width, GetMaximum(page));
        var padding = page.Padding;
        // Insets are whole units, so a difference below half a unit means it is already applied.
        if (Math.Abs(padding.Left - inset) >= 0.5 || Math.Abs(padding.Right - inset) >= 0.5)
        {
            page.Padding = new Thickness(inset, padding.Top, inset, padding.Bottom);
        }
    }
}
