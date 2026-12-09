namespace SSSKL.Mobile.Presentation.Motion;

/// <summary>
/// When list rows animate. Rows that were just added to a list (a first load, the next page, a refresh) fade and
/// slide in, one shortly after the other. A row that only comes into view while scrolling, or that a recycled
/// cell shows again, appears at once: CollectionView reuses its cells, so animating every bind would replay the
/// effect on each scroll.
/// </summary>
public static class ListMotion
{
    /// <summary>A row added longer ago than this appears without animation.</summary>
    public static readonly TimeSpan FreshFor = TimeSpan.FromMilliseconds(900);

    /// <summary>Rows added within this time of each other count as one batch (one page) and are staggered.</summary>
    public static readonly TimeSpan BatchGap = TimeSpan.FromMilliseconds(150);

    /// <summary>The delay between two rows of a batch.</summary>
    public static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(35);

    /// <summary>Rows after this many in a batch start together, so a long page doesn't trickle in.</summary>
    public const int MaxStaggered = 8;

    public const uint AppearMilliseconds = 260;
    public const uint RemoveMilliseconds = 200;

    /// <summary>How far (device-independent units) an appearing row slides up.</summary>
    public const double AppearOffset = 14;

    /// <summary>
    /// The delay before a row's appear animation, or null when it should show without one: added too long ago
    /// (it scrolled into view later, or its cell was recycled).
    /// </summary>
    public static TimeSpan? AppearDelay(TimeSpan sinceAdded, int indexInBatch)
    {
        if (sinceAdded < TimeSpan.Zero || sinceAdded > FreshFor)
        {
            return null;
        }
        return Stagger * Math.Clamp(indexInBatch, 0, MaxStaggered);
    }

    /// <summary>The index of a row in its batch: 0 for the first row after a pause, else one past the previous row.</summary>
    public static int NextIndexInBatch(TimeSpan sincePreviousAdd, int previousIndex) =>
        sincePreviousAdd >= TimeSpan.Zero && sincePreviousAdd <= BatchGap ? previousIndex + 1 : 0;
}
