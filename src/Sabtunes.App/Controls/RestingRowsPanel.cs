using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// Stacks equally high rows, creating only those in view, and lets one of them, <see cref="RestItemProperty"/>,
/// always scroll up to the top: when too few rows follow it, the space below stays empty.
/// </summary>
/// <remarks>
/// A stock <see cref="VirtualizingStackPanel"/> stops scrolling at its last row, and only estimates where a row
/// that is out of view would be.
/// </remarks>
public sealed class RestingRowsPanel : VirtualizingPanel, IScrollInfo
{
    /// <summary>
    /// Identifies the RestItem attached property: the item whose row the list rests at. Inherited, so it is set on
    /// the list and reaches the panel and the scroll viewer in its template.
    /// </summary>
    public static readonly DependencyProperty RestItemProperty = DependencyProperty.RegisterAttached(
        "RestItem",
        typeof(object),
        typeof(RestingRowsPanel),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnRestItemChanged));

    // Kept on each side of the visible rows, so the arrow keys find the next row.
    private const int ExtraRows = 1;

    private const double SameHeightTolerance = 0.01;

    // Offsets this close are the same place: sums of fractional row heights differ in their last digits.
    private const double SamePlace = 0.5;

    private double _offset;
    private Size _viewport;
    private double _extentHeight;
    private int _restIndex = -1;
    private bool _isRestIndexKnown;

    // The item and index the offset was last laid out for.
    private object? _laidOutRestItem;
    private int _laidOutRestIndex = -1;

    /// <summary>Gets the height of a row; 0 until there is one.</summary>
    public double RowHeight { get; private set; }

    /// <summary>Gets the offset at which the resting row is at the top.</summary>
    public double RestOffset => Math.Max(RestIndex, 0) * RowHeight;

    public bool CanVerticallyScroll { get; set; }

    public bool CanHorizontallyScroll { get; set; }

    public double ExtentWidth => _viewport.Width;

    public double ExtentHeight => _extentHeight;

    public double ViewportWidth => _viewport.Width;

    public double ViewportHeight => _viewport.Height;

    public double HorizontalOffset => 0;

    public double VerticalOffset => _offset;

    public ScrollViewer? ScrollOwner { get; set; }

    protected override bool HasLogicalOrientation => true;

    protected override Orientation LogicalOrientation => Orientation.Vertical;

    private ItemCollection? Items => ItemsControl.GetItemsOwner(this)?.Items;

    private int RestIndex
    {
        get
        {
            if (!_isRestIndexKnown)
            {
                _restIndex = GetRestItem(this) is { } item ? Items?.IndexOf(item) ?? -1 : -1;
                _isRestIndexKnown = true;
            }

            return _restIndex;
        }
    }

    public static object? GetRestItem(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(RestItemProperty);
    }

    public static void SetRestItem(DependencyObject element, object? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(RestItemProperty, value);
    }

    public void LineUp() => SetVerticalOffset(_offset - RowHeight);

    public void LineDown() => SetVerticalOffset(_offset + RowHeight);

    public void PageUp() => SetVerticalOffset(_offset - _viewport.Height);

    public void PageDown() => SetVerticalOffset(_offset + _viewport.Height);

    public void MouseWheelUp() => SetVerticalOffset(_offset - (SystemParameters.WheelScrollLines * RowHeight));

    public void MouseWheelDown() => SetVerticalOffset(_offset + (SystemParameters.WheelScrollLines * RowHeight));

    // Rows are as wide as the list: there is nothing to scroll sideways.
    public void LineLeft()
    {
    }

    public void LineRight()
    {
    }

    public void PageLeft()
    {
    }

    public void PageRight()
    {
    }

    public void MouseWheelLeft()
    {
    }

    public void MouseWheelRight()
    {
    }

    public void SetHorizontalOffset(double offset)
    {
    }

    public void SetVerticalOffset(double offset)
    {
        var wanted = ClampOffset(offset);
        if (wanted != _offset)
        {
            _offset = wanted;
            InvalidateMeasure();
            ScrollOwner?.InvalidateScrollInfo();
        }
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        ArgumentNullException.ThrowIfNull(visual);
        if (rectangle.IsEmpty || visual == this || !IsAncestorOf(visual))
        {
            return Rect.Empty;
        }

        var bounds = visual.TransformToAncestor(this).TransformBounds(rectangle);
        var before = _offset;
        if (bounds.Top < 0)
        {
            SetVerticalOffset(_offset + bounds.Top);
        }
        else if (bounds.Bottom > _viewport.Height)
        {
            SetVerticalOffset(_offset + bounds.Bottom - _viewport.Height);
        }

        bounds.Offset(0, before - _offset);
        return bounds;
    }

    protected override void BringIndexIntoView(int index)
    {
        var top = index * RowHeight;
        if (top < _offset)
        {
            SetVerticalOffset(top);
        }
        else if (top + RowHeight > _offset + _viewport.Height)
        {
            SetVerticalOffset(top + RowHeight - _viewport.Height);
        }

        // The caller looks for the row right after this.
        UpdateLayout();
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        _isRestIndexKnown = false;
        switch (args.Action)
        {
            case NotifyCollectionChangedAction.Remove:
            case NotifyCollectionChangedAction.Replace:
                RemoveRows(args.Position, args.ItemUICount);
                break;
            case NotifyCollectionChangedAction.Move:
                RemoveRows(args.OldPosition, args.ItemUICount);
                break;
        }

        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // The generator is only connected once the children were asked for.
        _ = InternalChildren;
        var count = Items?.Count ?? 0;
        var viewport = new Size(
            double.IsFinite(availableSize.Width) ? availableSize.Width : 0,
            double.IsFinite(availableSize.Height) ? availableSize.Height : 0);
        if (count == 0)
        {
            RowHeight = 0;
            _laidOutRestItem = null;
        }
        else
        {
            if (RowHeight == 0)
            {
                // The first rows ever: start at the resting place rather than scroll there.
                CreateRows(0, 0);
                RowHeight = MeasureRows(viewport.Width);
                _offset = RestOffset;
            }
            else
            {
                FollowRestRow();
            }

            _laidOutRestItem = GetRestItem(this);
            _laidOutRestIndex = RestIndex;
        }

        UpdateScrollInfo(viewport, count);
        LayOutVisibleRows(count);
        return viewport;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var index = ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(i, 0));
            InternalChildren[i].Arrange(new Rect(0, (index * RowHeight) - _offset, finalSize.Width, RowHeight));
        }

        return finalSize;
    }

    // Inherited by everything in the list, so also called for each element of each row.
    private static void OnRestItemChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is RestingRowsPanel panel)
        {
            panel._isRestIndexKnown = false;
            panel.InvalidateMeasure();
        }
        else if (element is MagneticScrollViewer viewer)
        {
            viewer.ReturnToRest();
        }
    }

    // Rows added or removed above the resting row must not push it from its place on screen. Scrolled up from there,
    // the rows being looked at come first.
    private void FollowRestRow()
    {
        var isSameRow = _laidOutRestItem is not null && _laidOutRestItem == GetRestItem(this) && RestIndex >= 0 && _laidOutRestIndex >= 0;
        if (isSameRow && _offset > (_laidOutRestIndex * RowHeight) - SamePlace)
        {
            _offset += (RestIndex - _laidOutRestIndex) * RowHeight;
        }
    }

    private void LayOutVisibleRows(int count)
    {
        if (count == 0)
        {
            RecycleRowsOutside(0, -1);
            return;
        }

        CreateVisibleRows(count);
        var measured = MeasureRows(_viewport.Width);
        if (Math.Abs(measured - RowHeight) > SameHeightTolerance)
        {
            // The theme changed the rows: keep the same row at the top.
            _offset *= measured / RowHeight;
            RowHeight = measured;
            UpdateScrollInfo(_viewport, count);
            CreateVisibleRows(count);
            MeasureRows(_viewport.Width);
        }
    }

    private void CreateVisibleRows(int count)
    {
        var first = Math.Clamp((int)(_offset / RowHeight) - ExtraRows, 0, count - 1);
        var last = Math.Clamp((int)((_offset + _viewport.Height) / RowHeight) + ExtraRows, first, count - 1);
        RecycleRowsOutside(first, last);
        CreateRows(first, last);
    }

    private double MeasureRows(double width)
    {
        var height = 0d;
        foreach (UIElement row in InternalChildren)
        {
            row.Measure(new Size(width, double.PositiveInfinity));
            height = Math.Max(height, row.DesiredSize.Height);
        }

        // Rows without any height would mean creating all of them.
        return Math.Max(height, 1);
    }

    private void CreateRows(int first, int last)
    {
        var start = ItemContainerGenerator.GeneratorPositionFromIndex(first);
        var childIndex = start.Offset == 0 ? start.Index : start.Index + 1;
        using (ItemContainerGenerator.StartAt(start, GeneratorDirection.Forward, allowStartAtRealizedItem: true))
        {
            for (var i = first; i <= last; i++, childIndex++)
            {
                if (ItemContainerGenerator.GenerateNext(out _) is not UIElement row)
                {
                    return;
                }

                // New, or recycled from a row that was scrolled out.
                if (childIndex >= InternalChildren.Count || InternalChildren[childIndex] != row)
                {
                    InsertInternalChild(childIndex, row);
                    ItemContainerGenerator.PrepareItemContainer(row);
                }
            }
        }
    }

    private void RecycleRowsOutside(int first, int last)
    {
        var generator = (IRecyclingItemContainerGenerator)ItemContainerGenerator;
        for (var i = InternalChildren.Count - 1; i >= 0; i--)
        {
            var position = new GeneratorPosition(i, 0);
            var index = generator.IndexFromGeneratorPosition(position);

            // The row with the keyboard focus stays, or the arrow keys would stop working.
            if ((index < first || index > last) && !InternalChildren[i].IsKeyboardFocusWithin)
            {
                generator.Recycle(position, 1);
                RemoveInternalChildRange(i, 1);
            }
        }
    }

    private void RemoveRows(GeneratorPosition position, int rowCount)
    {
        if (rowCount > 0)
        {
            RemoveInternalChildRange(position.Index, rowCount);
        }
    }

    private void UpdateScrollInfo(Size viewport, int count)
    {
        var extentHeight = count == 0 ? 0 : Math.Max(count * RowHeight, RestOffset + viewport.Height);
        _viewport = viewport;
        _extentHeight = extentHeight;
        _offset = ClampOffset(_offset);
        ScrollOwner?.InvalidateScrollInfo();
    }

    private double ClampOffset(double offset) => Math.Clamp(offset, 0, Math.Max(0, _extentHeight - _viewport.Height));
}
