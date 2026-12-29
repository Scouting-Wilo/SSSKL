using System.Collections;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;

namespace SSSKL.Mobile.Controls;

/// <summary>
/// Keeps a <see cref="CollectionView"/>'s header in view when its list fills from empty. On Android the list
/// otherwise opens on the first row with the header (saldo card, filters, subtitle) scrolled out of view: the
/// view models add a loaded page one item at a time and the RecyclerView keeps the first row at the top.
/// Hooked into every CollectionView from <c>MauiProgram</c> (its ItemsSource mapping).
/// </summary>
public static class HeaderAnchor
{
    private static readonly ConditionalWeakTable<CollectionView, Watcher> Watchers = new();

    public static void Watch(CollectionView view)
    {
#if ANDROID
        Watchers.GetValue(view, v => new Watcher(v)).Follow(view.ItemsSource as INotifyCollectionChanged);
#endif
    }

    private sealed class Watcher(CollectionView view)
    {
        private readonly WeakReference<CollectionView> _view = new(view);
        private INotifyCollectionChanged? _source;

        public void Follow(INotifyCollectionChanged? source)
        {
            if (ReferenceEquals(source, _source))
            {
                return;
            }
            if (_source is not null)
            {
                _source.CollectionChanged -= OnCollectionChanged;
            }
            _source = source;
            if (source is not null)
            {
                source.CollectionChanged += OnCollectionChanged;
            }
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // The first item(s) of a list that was empty: a first load, a refresh or a filter change.
            if (e.Action != NotifyCollectionChangedAction.Add
                || sender is not ICollection items
                || items.Count != (e.NewItems?.Count ?? 0)
                || !_view.TryGetTarget(out var view))
            {
                if (_source is not null && !_view.TryGetTarget(out _))
                {
                    _source.CollectionChanged -= OnCollectionChanged;
                    _source = null;
                }
                return;
            }
            if (view.Header is null)
            {
                return;
            }
            // After the rest of the page has been added (the view models add it in one go on this thread).
            view.Dispatcher.Dispatch(() => ScrollToHeader(view));
        }

        private static void ScrollToHeader(CollectionView view)
        {
#if ANDROID
            (view.Handler?.PlatformView as AndroidX.RecyclerView.Widget.RecyclerView)?.ScrollToPosition(0);
#endif
        }
    }
}
