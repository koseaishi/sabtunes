using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Sabtunes.App.Controls;
using static Sabtunes.App.Views.VisualTreeSearch;

namespace Sabtunes.App.Views;

/// <summary>
/// Holds a tile of a grouped, virtualized grid at its height on screen while the grid changes width and lays its
/// rows out again.
/// </summary>
internal sealed class GridAnchor
{
    // The grid only knows the height of groups it has laid out, so each correction can move things once more.
    // The limits only matter if that never ends.
    private const int MaximumPasses = 24;
    private const int MaximumLateCorrections = 24;
    private const double Tolerance = 0.5;

    private readonly ListBox _grid;
    private Target? _held;
    private int _lateCorrections;

    /// <summary>Initializes a new instance of the <see cref="GridAnchor"/> class.</summary>
    /// <param name="grid">The grid.</param>
    public GridAnchor(ListBox grid)
    {
        _grid = grid;

        // The user moving through the grid always wins. Shift alone moves nothing, and is held while peeking (AlbumPeek).
        grid.PreviewMouseWheel += (_, _) => Release();
        grid.PreviewMouseDown += (_, _) => Release();
        grid.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.LeftShift or Key.RightShift))
            {
                Release();
            }
        };
    }

    /// <summary>Gets where a tile is drawn, measured from the top of the grid's visible area.</summary>
    /// <param name="item">The tile's item.</param>
    /// <returns>The tile's top, or <see langword="null"/> when no part of it is visible.</returns>
    public double? FindVisibleTop(object item)
    {
        if (FindDescendant<ScrollContentPresenter>(_grid) is not { } viewport
            || FindGroup(item) is not { } group
            || Locate(group, item, viewport) is not { } place)
        {
            return null;
        }

        return place.Top + place.Height > 0 && place.Top < viewport.ActualHeight ? place.Top : null;
    }

    /// <summary>
    /// Applies pending layout and scrolls so that a tile is at the given height, or as near as keeps it fully
    /// visible. Nothing is drawn in between, so the user sees a single change. Replaces an earlier hold.
    /// </summary>
    /// <param name="item">The tile's item.</param>
    /// <param name="top">The wanted top, from the top of the visible area.</param>
    public void Hold(object item, double top)
    {
        Release();
        if (FindGroup(item) is not { } group)
        {
            return;
        }

        var target = new Target(group, item, top);
        var above = 0d;
        var below = double.PositiveInfinity;
        for (var pass = 0; pass < MaximumPasses; pass++)
        {
            _grid.UpdateLayout();
            var step = ScrollCloser(target);
            if (step == Step.Settled)
            {
                break;
            }

            if (step == Step.GroupNotLaidOut)
            {
                SearchGroup(group, ref above, ref below);
            }
        }

        // The groups just off screen are laid out in the background afterwards, and the list scrolls itself again
        // when their heights change. That is corrected before it is drawn, until the grid is idle.
        _held = target;
        _lateCorrections = 0;
        _grid.LayoutUpdated += OnLayoutUpdated;
        _grid.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
        {
            if (_held == target)
            {
                Release();
            }
        });
    }

    /// <summary>Lets the grid scroll freely again.</summary>
    public void Release()
    {
        _held = null;
        _grid.LayoutUpdated -= OnLayoutUpdated;
    }

    // Must not cause a layout itself: that would call this again before it returns.
    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (_held is { } target && ScrollCloser(target) != Step.Settled && ++_lateCorrections >= MaximumLateCorrections)
        {
            Release();
        }
    }

    // One step; where it ends up is only known after the next layout.
    private Step ScrollCloser(Target target)
    {
        // Settled as well when the list was replaced meanwhile (a search or a scan): there is nothing left to hold.
        if (_grid.Items.Groups?.Contains(target.Group) is not true
            || FindDescendant<ScrollViewer>(_grid) is not { } scroller
            || FindDescendant<ScrollContentPresenter>(_grid) is not { } viewport)
        {
            return Step.Settled;
        }

        if (Locate(target.Group, target.Item, viewport) is not { } place)
        {
            return Step.GroupNotLaidOut;
        }

        // Below the group's header, which stays at the top of the visible area, and above the bottom edge.
        var wanted = Math.Max(place.HeaderHeight, Math.Min(target.Top, viewport.ActualHeight - place.Height));
        var offset = Math.Clamp(scroller.VerticalOffset + place.Top - wanted, 0, scroller.ScrollableHeight);
        if (Math.Abs(offset - scroller.VerticalOffset) < Tolerance)
        {
            return Step.Settled;
        }

        scroller.ScrollToVerticalOffset(offset);
        return Step.Scrolled;
    }

    // Halves the part of the grid the group can be in. WPF's own BringIndexIntoView does nothing in a grouped list.
    private void SearchGroup(CollectionViewGroup group, ref double above, ref double below)
    {
        if (FindDescendant<ScrollViewer>(_grid) is not { } scroller || _grid.Items.Groups is not { } groups)
        {
            return;
        }

        var isFurtherDown = groups.Take(groups.IndexOf(group)).Any(earlier =>
            _grid.ItemContainerGenerator.ContainerFromItem(earlier) is not null);
        if (isFurtherDown)
        {
            above = scroller.VerticalOffset;
        }
        else
        {
            below = scroller.VerticalOffset;
        }

        // Heights are estimates until a group is laid out, so everything can shift during the search. When that
        // leaves no room for the group, start over: by now most heights are known.
        var end = Math.Min(below, scroller.ScrollableHeight);
        if (above >= end - 1 && double.IsFinite(below))
        {
            above = 0;
            below = double.PositiveInfinity;
            end = scroller.ScrollableHeight;
        }

        scroller.ScrollToVerticalOffset(above < end - 1 ? (above + end) / 2 : end);
    }

    // Works the place out from the group's, since all tiles have the same size. The tile itself cannot be asked:
    // one that is scrolled out may not exist, or still be where an earlier layout put it.
    private TilePlace? Locate(CollectionViewGroup group, object item, ScrollContentPresenter viewport)
    {
        if (_grid.ItemContainerGenerator.ContainerFromItem(group) is not GroupItem container
            || !viewport.IsAncestorOf(container)
            || FindDescendant<ItemsPresenter>(container) is not { } tiles
            || FindDescendant<ListBoxItem>(viewport) is not { ActualWidth: > 0 } sample)
        {
            return null;
        }

        var columns = Math.Max(1, (int)(tiles.ActualWidth / sample.ActualWidth));
        var row = group.Items.IndexOf(item) / columns;
        var top = tiles.TranslatePoint(default, viewport).Y + (row * sample.ActualHeight);
        return new TilePlace(top, sample.ActualHeight, FindDescendant<StickyHeader>(container)?.ActualHeight ?? 0);
    }

    private CollectionViewGroup? FindGroup(object item) =>
        _grid.Items.Groups?.OfType<CollectionViewGroup>().FirstOrDefault(group => group.Items.Contains(item));

    private enum Step
    {
        Settled,
        Scrolled,
        GroupNotLaidOut,
    }

    // Not a record: a new hold on the same tile must not be mistaken for the old one.
    private sealed class Target(CollectionViewGroup group, object item, double top)
    {
        public CollectionViewGroup Group { get; } = group;

        public object Item { get; } = item;

        public double Top { get; } = top;
    }

    /// <param name="Top">The tile's top, from the top of the visible area.</param>
    /// <param name="Height">The tile's height.</param>
    /// <param name="HeaderHeight">The height of its group's header.</param>
    private readonly record struct TilePlace(double Top, double Height, double HeaderHeight);
}
