using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// A group's header that stays at the top of the list while its items scroll past, until the next group pushes it
/// out. Use it as <c>PART_Header</c> in a <see cref="GroupItem"/> template, above the items in z-order, with an
/// opaque background in the header template.
/// </summary>
/// <remarks>
/// The header keeps its place in the layout and is only drawn lower, so the list's virtualization is not affected.
/// It also keeps its group from being wider than the visible area (see <see cref="LimitGroupWidth"/>).
/// </remarks>
public sealed class StickyHeader : ContentPresenter
{
    // Smaller moves cannot be seen.
    private const double MinimumMove = 0.01;

    private readonly TranslateTransform _shift = new();
    private GroupItem? _group;
    private ScrollContentPresenter? _viewport;

    public StickyHeader()
    {
        RenderTransform = _shift;
        Loaded += OnLoaded;
        Unloaded += (_, _) => Detach();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Detach();
        _group = TemplatedParent as GroupItem;
        _viewport = FindViewport();
        if (_group is null || _viewport is null)
        {
            return;
        }

        // Scrolling, resizing and new albums all end in a layout pass, and this runs before the result is drawn.
        LayoutUpdated += OnLayoutUpdated;
        _group.RequestBringIntoView += OnItemRequestBringIntoView;
        LimitGroupWidth(_group, _viewport);
        Stick();
    }

    // Groups kept just off screen are not laid out again when the list gets narrower. Left at their old width they
    // would stretch the whole list, and the groups on screen would keep columns that no longer fit.
    // Bound here because a binding in the group's style reports an error whenever a group is recycled.
    private static void LimitGroupWidth(GroupItem group, ScrollContentPresenter viewport) =>
        group.SetBinding(MaxWidthProperty, new Binding(nameof(ActualWidth)) { Source = viewport });

    private void Detach()
    {
        LayoutUpdated -= OnLayoutUpdated;
        if (_group is not null)
        {
            _group.RequestBringIntoView -= OnItemRequestBringIntoView;
            BindingOperations.ClearBinding(_group, MaxWidthProperty);
        }

        _group = null;
        _viewport = null;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => Stick();

    private void Stick()
    {
        // A recycled group can be out of the tree for a moment.
        if (_group is null || _viewport is null || !_viewport.IsAncestorOf(_group))
        {
            return;
        }

        var scrolledPast = -_group.TranslatePoint(default, _viewport).Y;
        var room = Math.Max(0, _group.ActualHeight - ActualHeight);
        var shift = Math.Clamp(scrolledPast, 0, room);
        if (Math.Abs(shift - _shift.Y) > MinimumMove)
        {
            _shift.Y = shift;
        }
    }

    // An item brought to the top of the list would end up behind the header, so ask for the header's height as well.
    private void OnItemRequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        if (e.TargetObject is ListBoxItem item && e.TargetRect.IsEmpty && ActualHeight > 0)
        {
            e.Handled = true;
            item.BringIntoView(new Rect(0, -ActualHeight, item.ActualWidth, item.ActualHeight + ActualHeight));
        }
    }

    private ScrollContentPresenter? FindViewport()
    {
        DependencyObject? node = this;
        while (node is not null and not ScrollContentPresenter)
        {
            node = VisualTreeHelper.GetParent(node);
        }

        return node as ScrollContentPresenter;
    }
}
