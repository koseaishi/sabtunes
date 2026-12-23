using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sabtunes.App.Views;

/// <summary>
/// Selecting list items by dragging a box over them, as in Explorer. Rows the box touches are selected; with Ctrl
/// held at the start they are added to the selection instead. Near or past an edge the list scrolls, and the
/// box keeps its start point in the content, so it grows over rows scrolled into view.
/// </summary>
/// <remarks>The list must scroll by pixels (<c>VirtualizingPanel.ScrollUnit="Pixel"</c>).</remarks>
internal static class BoxSelection
{
    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(BoxState), typeof(BoxSelection));

    private static readonly TimeSpan ScrollInterval = TimeSpan.FromMilliseconds(30);

    // Scrolling speeds up the further past the edge the pointer is.
    private const double EdgeZone = 16;
    private const double MinScrollStep = 4;
    private const double MaxScrollStep = 48;

    public static bool IsActive(ListBox list) => list.GetValue(StateProperty) is not null;

    /// <summary>Starts a box at a point of the list.</summary>
    /// <param name="list">The list.</param>
    /// <param name="start">Where the press was, in the list's coordinates.</param>
    /// <param name="captureMouse">Whether the list takes the mouse; off for tests, which have no real pointer.</param>
    public static void Begin(ListBox list, Point start, bool captureMouse = true)
    {
        if (FindDescendant<ScrollViewer>(list) is not { } scroller)
        {
            return;
        }

        var adds = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var state = new BoxState(
            scroller,
            new Point(start.X + scroller.HorizontalOffset, start.Y + scroller.VerticalOffset),
            adds ? list.SelectedItems.Cast<object>().ToHashSet() : []);
        // Set first: clearing the selection below must already count as box selection.
        DragItems.SetIsBoxSelecting(list, true);
        if (!adds)
        {
            list.UnselectAll();
        }

        state.Adorner = new SelectionBoxAdorner(
            list,
            (Brush)list.FindResource("SelectionBoxFillBrush"),
            (Brush)list.FindResource("SelectionBoxBorderBrush"));
        AdornerLayer.GetAdornerLayer(list)?.Add(state.Adorner);

        list.SetValue(StateProperty, state);
        if (captureMouse)
        {
            state.Timer = new DispatcherTimer(ScrollInterval, DispatcherPriority.Input, (_, _) => ScrollStep(list), list.Dispatcher);
            state.Timer.Start();
            list.CaptureMouse();
            list.LostMouseCapture += OnLostMouseCapture;
        }

        Update(list, start);
    }

    /// <summary>Moves the box's free corner to the pointer.</summary>
    public static void Update(ListBox list, Point pointer)
    {
        if (list.GetValue(StateProperty) is not BoxState state)
        {
            return;
        }

        state.Pointer = pointer;
        Apply(list, state);
    }

    /// <summary>Removes the box; the selection stays.</summary>
    public static void End(ListBox list)
    {
        if (list.GetValue(StateProperty) is not BoxState state)
        {
            return;
        }

        list.ClearValue(StateProperty);
        DragItems.SetIsBoxSelecting(list, false);
        list.LostMouseCapture -= OnLostMouseCapture;
        state.Timer?.Stop();
        if (state.Adorner is not null)
        {
            AdornerLayer.GetAdornerLayer(list)?.Remove(state.Adorner);
        }

        if (list.IsMouseCaptured)
        {
            list.ReleaseMouseCapture();
        }
    }

    private static void OnLostMouseCapture(object sender, MouseEventArgs e) => End((ListBox)sender);

    /// <summary>
    /// One tick of the edge scrolling: scrolls while the pointer is held near or past the top or bottom, even when
    /// the mouse does not move.
    /// </summary>
    /// <param name="list">The list.</param>
    internal static void ScrollStep(ListBox list)
    {
        if (list.GetValue(StateProperty) is not BoxState state)
        {
            return;
        }

        var y = state.Pointer.Y;
        var step = y < EdgeZone ? -(EdgeZone - y) : y > list.ActualHeight - EdgeZone ? y - (list.ActualHeight - EdgeZone) : 0;
        if (step == 0)
        {
            return;
        }

        step = Math.Sign(step) * Math.Clamp(Math.Abs(step), MinScrollStep, MaxScrollStep);
        state.Scroller.ScrollToVerticalOffset(state.Scroller.VerticalOffset + step);
        list.UpdateLayout();
        Apply(list, state);
    }

    private static void Apply(ListBox list, BoxState state)
    {
        var scroller = state.Scroller;
        var start = new Point(state.Start.X - scroller.HorizontalOffset, state.Start.Y - scroller.VerticalOffset);
        var box = new Rect(start, state.Pointer);

        // Drawn inside the list; rows outside it are judged against the whole box.
        var drawn = box;
        drawn.Intersect(new Rect(list.RenderSize));
        state.Adorner!.Box = drawn;

        // Rows on screen follow the box; rows scrolled out of view keep what they had.
        foreach (var container in RealizedContainers(list))
        {
            var bounds = container.TransformToAncestor(list).TransformBounds(new Rect(container.RenderSize));
            var item = container.DataContext;
            if (item is null)
            {
                continue;
            }

            if (box.IntersectsWith(bounds))
            {
                state.Boxed.Add(item);
            }
            else
            {
                state.Boxed.Remove(item);
            }
        }

        var wanted = new HashSet<object>(state.Initial);
        wanted.UnionWith(state.Boxed);
        var selected = list.SelectedItems;
        foreach (var item in selected.Cast<object>().Where(item => !wanted.Contains(item)).ToList())
        {
            selected.Remove(item);
        }

        // In list order, so the selection reads top to bottom.
        var already = selected.Cast<object>().ToHashSet();
        foreach (var item in list.Items.Cast<object>().Where(item => wanted.Contains(item) && !already.Contains(item)).ToList())
        {
            selected.Add(item);
        }
    }

    // Every item container on screen, also inside groups; the walk stops at each container.
    private static IEnumerable<ListBoxItem> RealizedContainers(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ListBoxItem { IsVisible: true } container)
            {
                yield return container;
            }
            else if (child is not ListBoxItem)
            {
                foreach (var nested in RealizedContainers(child))
                {
                    yield return nested;
                }
            }
        }
    }

    private static T? FindDescendant<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                return match;
            }

            if (FindDescendant<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private sealed class BoxState(ScrollViewer scroller, Point start, HashSet<object> initial)
    {
        public ScrollViewer Scroller { get; } = scroller;

        /// <summary>Gets the start corner in content coordinates (it scrolls with the rows).</summary>
        public Point Start { get; } = start;

        public HashSet<object> Initial { get; } = initial;

        public HashSet<object> Boxed { get; } = [];

        public Point Pointer { get; set; }

        public SelectionBoxAdorner? Adorner { get; set; }

        public DispatcherTimer? Timer { get; set; }
    }
}
