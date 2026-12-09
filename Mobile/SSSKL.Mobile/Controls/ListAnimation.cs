using System.Collections;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using SSSKL.Mobile.Presentation.Motion;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// Row animations for a <see cref="CollectionView"/>: rows that were just added fade and slide in, and
/// <see cref="AnimateRemovalAsync"/> fades a row out before its view model removes it. Set
/// <c>ListAnimation.Rows="True"</c> on the CollectionView (it notes when items are added) and
/// <c>ListAnimation.Row="True"</c> on the root of its item template (it animates when it is bound to such an item).
/// Timing rules are in <see cref="ListMotion"/>; with the system's reduce-motion setting on, nothing animates.
/// </summary>
public static class ListAnimation
{
    public static readonly BindableProperty RowsProperty = BindableProperty.CreateAttached(
        "Rows", typeof(bool), typeof(ListAnimation), false, propertyChanged: OnRowsChanged);

    public static readonly BindableProperty RowProperty = BindableProperty.CreateAttached(
        "Row", typeof(bool), typeof(ListAnimation), false, propertyChanged: OnRowChanged);

    /// <summary>The collection a list watches, so it can stop watching when ItemsSource changes.</summary>
    private static readonly BindableProperty WatchedProperty = BindableProperty.CreateAttached(
        "Watched", typeof(INotifyCollectionChanged), typeof(ListAnimation), null);

    /// <summary>When each item was added and its place in that batch; keyed by reference, dropped with the item.</summary>
    private static readonly ConditionalWeakTable<object, Added> AddedItems = new();

    /// <summary>The row view that shows an item, so a removal can animate it.</summary>
    private static readonly ConditionalWeakTable<object, WeakReference<VisualElement>> RowViews = new();

    /// <summary>Bumped whenever a row starts something new, so a stale appear animation leaves it alone.</summary>
    private static readonly BindableProperty GenerationProperty = BindableProperty.CreateAttached(
        "Generation", typeof(int), typeof(ListAnimation), 0);

    private static long _lastAddTicks;
    private static int _lastIndex;

    public static bool GetRows(BindableObject view) => (bool)view.GetValue(RowsProperty);
    public static void SetRows(BindableObject view, bool value) => view.SetValue(RowsProperty, value);
    public static bool GetRow(BindableObject view) => (bool)view.GetValue(RowProperty);
    public static void SetRow(BindableObject view, bool value) => view.SetValue(RowProperty, value);

    /// <summary>
    /// Fades out the row that shows <paramref name="item"/>, if one is on screen; the caller removes the item
    /// afterwards. Returns at once when the row isn't realized or motion is reduced.
    /// </summary>
    public static async Task AnimateRemovalAsync(object item)
    {
        if (ReducedMotion.IsOn
            || !RowViews.TryGetValue(item, out var reference)
            || !reference.TryGetTarget(out var view)
            || !ReferenceEquals(view.BindingContext, item)
            || view.Handler is null)
        {
            return;
        }
        Bump(view);
        view.CancelAnimations();
        await Task.WhenAll(
            view.FadeToAsync(0, ListMotion.RemoveMilliseconds, Easing.CubicIn),
            view.ScaleToAsync(0.96, ListMotion.RemoveMilliseconds, Easing.CubicIn));
    }

    private static void OnRowsChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not ItemsView list)
        {
            return;
        }
        list.PropertyChanged -= OnListPropertyChanged;
        Watch(list, null);
        if ((bool)newValue)
        {
            list.PropertyChanged += OnListPropertyChanged;
            Watch(list, list.ItemsSource as INotifyCollectionChanged);
        }
    }

    private static void OnListPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is ItemsView list && e.PropertyName == ItemsView.ItemsSourceProperty.PropertyName)
        {
            Watch(list, list.ItemsSource as INotifyCollectionChanged);
            // A new list of items (not one collection being filled) appears as one batch.
            if (list.ItemsSource is IEnumerable items)
            {
                NoteAdded(items);
            }
        }
    }

    private static void Watch(BindableObject list, INotifyCollectionChanged? source)
    {
        if (list.GetValue(WatchedProperty) is INotifyCollectionChanged old)
        {
            old.CollectionChanged -= OnCollectionChanged;
        }
        list.SetValue(WatchedProperty, source);
        if (source is not null)
        {
            source.CollectionChanged += OnCollectionChanged;
        }
    }

    private static void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Only additions animate: a replaced row (an order marked "correction pending") updates in place.
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is not null)
        {
            NoteAdded(e.NewItems);
        }
    }

    private static void NoteAdded(IEnumerable items)
    {
        foreach (var item in items)
        {
            if (item is null)
            {
                continue;
            }
            var now = Environment.TickCount64;
            _lastIndex = ListMotion.NextIndexInBatch(TimeSpan.FromMilliseconds(now - _lastAddTicks), _lastIndex);
            _lastAddTicks = now;
            AddedItems.AddOrUpdate(item, new Added(now, _lastIndex));
        }
    }

    private static void OnRowChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not VisualElement row)
        {
            return;
        }
        row.BindingContextChanged -= OnRowBound;
        if ((bool)newValue)
        {
            row.BindingContextChanged += OnRowBound;
            OnRowBound(row, EventArgs.Empty);
        }
    }

    private static void OnRowBound(object? sender, EventArgs e)
    {
        if (sender is not VisualElement row)
        {
            return;
        }
        var generation = Bump(row);
        row.CancelAnimations();
        var item = row.BindingContext;
        if (item is null)
        {
            Reset(row);
            return;
        }
        RowViews.AddOrUpdate(item, new WeakReference<VisualElement>(row));

        TimeSpan? delay = null;
        if (AddedItems.TryGetValue(item, out var added))
        {
            // One appearance per item: a later bind (a recycled cell) shows it at once.
            AddedItems.Remove(item);
            delay = ListMotion.AppearDelay(TimeSpan.FromMilliseconds(Environment.TickCount64 - added.Ticks), added.Index);
        }
        if (delay is null || ReducedMotion.IsOn)
        {
            Reset(row);
            return;
        }

        row.Opacity = 0;
        row.Scale = 1;
        row.TranslationY = ListMotion.AppearOffset;
        _ = AppearAsync(row, generation, delay.Value);
    }

    private static int Bump(BindableObject row)
    {
        var generation = (int)row.GetValue(GenerationProperty) + 1;
        row.SetValue(GenerationProperty, generation);
        return generation;
    }

    private static bool IsCurrent(BindableObject row, int generation) => (int)row.GetValue(GenerationProperty) == generation;

    private static async Task AppearAsync(VisualElement row, int generation, TimeSpan delay)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay);
            }
            if (!IsCurrent(row, generation))
            {
                return; // recycled or removed meanwhile; that set the row up
            }
            await Task.WhenAll(
                row.FadeToAsync(1, ListMotion.AppearMilliseconds, Easing.CubicOut),
                row.TranslateToAsync(0, 0, ListMotion.AppearMilliseconds, Easing.CubicOut));
        }
        finally
        {
            // Never leave a row invisible, whatever interrupted the animation.
            if (IsCurrent(row, generation))
            {
                Reset(row);
            }
        }
    }

    private static void Reset(VisualElement row)
    {
        row.Opacity = 1;
        row.Scale = 1;
        row.TranslationY = 0;
    }

    private sealed record Added(long Ticks, int Index);
}
