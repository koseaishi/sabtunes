using System.Windows.Controls;

namespace Sabtunes.App.Views;

/// <summary>
/// Keeps the first row in view at its height while a list changes how its rows are laid out.
/// </summary>
/// <param name="list">The list. Where not all rows exist, they have one height and are below each other.</param>
internal sealed class KeptRow(ListBox list)
{
    // Rows that did not exist before can move things once more after each correction. Only matters if that never ends.
    private const int MaximumCorrections = 8;
    private const double Tolerance = 0.5;

    private object? _item;
    private double _top;

    // Where the list was scrolled to then, and where that put the row.
    private (double Offset, double Top)? _settled;
    private int _corrections;

    /// <summary>Remembers the first row in view. To be called right before the layout changes.</summary>
    public void Remember()
    {
        _corrections = 0;

        // The same one as last time while nobody has scrolled or moved rows: a short list may not reach far enough to put it at its
        // height, and changing back has to end where it began.
        if (_settled is { } settled && _item is not null && list.Items.Contains(_item)
            && FindScroller() is { } scroller && Math.Abs(scroller.VerticalOffset - settled.Offset) < Tolerance
            && FindTop(_item, scroller) is { } top && Math.Abs(top - settled.Top) < Tolerance)
        {
            return;
        }

        var first = VisualTreeSearch.FindFirstInView(list);
        _item = first?.DataContext;
        _top = first?.TranslatePoint(default, list).Y ?? 0;
        _settled = null;
    }

    /// <summary>Scrolls towards the row's height. Where that ends up is only known after the next layout.</summary>
    /// <returns><see langword="false"/> once the row is there, or as near as the list can scroll.</returns>
    public bool ScrollCloser()
    {
        if (_item is null || FindScroller() is not { } scroller || FindTop(_item, scroller) is not { } top)
        {
            return false;
        }

        var wanted = Math.Clamp(scroller.VerticalOffset + top - _top, 0, scroller.ScrollableHeight);
        if (Math.Abs(wanted - scroller.VerticalOffset) < Tolerance || ++_corrections > MaximumCorrections)
        {
            _settled = (scroller.VerticalOffset, top);
            return false;
        }

        scroller.ScrollToVerticalOffset(wanted);
        return true;
    }

    private ScrollViewer? FindScroller() => VisualTreeSearch.FindDescendant<ScrollViewer>(list);

    private double? FindTop(object item, ScrollViewer scroller)
    {
        if (list.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem row && list.IsAncestorOf(row))
        {
            return row.TranslatePoint(default, list).Y;
        }

        return VisualTreeSearch.FindDescendant<ListBoxItem>(list) is { } sample
            ? (list.Items.IndexOf(item) * sample.ActualHeight) - scroller.VerticalOffset
            : null;
    }
}
