using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Lets a list take items dragged with <see cref="DragItems"/>: a line shows where they go, and the list scrolls
/// near its edges. The drop runs <c>Command</c> with an <see cref="ItemsDrop"/>; when the command cannot execute
/// that drop, the list refuses it.
/// </summary>
public static class DropTarget
{
    /// <summary>Identifies the Command attached property.</summary>
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(DropTarget), new PropertyMetadata(null, OnCommandChanged));

    /// <summary>
    /// Identifies the DropsIntoRows attached property: items from elsewhere go into the row under the pointer
    /// (playlists in the playlists panel) instead of between rows. Items from the list itself still move between rows.
    /// </summary>
    public static readonly DependencyProperty DropsIntoRowsProperty = DependencyProperty.RegisterAttached(
        "DropsIntoRows", typeof(bool), typeof(DropTarget), new PropertyMetadata(false));

    /// <summary>
    /// Identifies the DropsAnywhere attached property: the place in the list does not matter, so all of it is outlined
    /// and items go to its end.
    /// </summary>
    public static readonly DependencyProperty DropsAnywhereProperty = DependencyProperty.RegisterAttached(
        "DropsAnywhere", typeof(bool), typeof(DropTarget), new PropertyMetadata(false));

    private static readonly DependencyProperty IndicatorProperty = DependencyProperty.RegisterAttached(
        "Indicator", typeof(DropIndicatorAdorner), typeof(DropTarget));

    // While dragging, hovering this close to the top or bottom scrolls the list.
    private const double ScrollMargin = 24;
    private const double ScrollStep = 12;

    // The line between two cards.
    private const double CardLineWidth = 4;

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    public static bool GetDropsIntoRows(DependencyObject element) => (bool)element.GetValue(DropsIntoRowsProperty);

    public static void SetDropsIntoRows(DependencyObject element, bool value) => element.SetValue(DropsIntoRowsProperty, value);

    public static bool GetDropsAnywhere(DependencyObject element) => (bool)element.GetValue(DropsAnywhereProperty);

    public static void SetDropsAnywhere(DependencyObject element, bool value) => element.SetValue(DropsAnywhereProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list)
        {
            return;
        }

        list.DragOver -= OnDragOver;
        list.DragLeave -= OnDragLeave;
        list.Drop -= OnDrop;
        list.AllowDrop = e.NewValue is not null;
        if (e.NewValue is not null)
        {
            list.DragOver += OnDragOver;
            list.DragLeave += OnDragLeave;
            list.Drop += OnDrop;
        }
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        var list = (ListBox)sender;
        e.Handled = true;
        var drop = FindDrop(list, e, out var indicate);
        if (drop is null || GetCommand(list)?.CanExecute(drop) != true)
        {
            e.Effects = DragDropEffects.None;
            HideIndicator(list);
            return;
        }

        e.Effects = IsFromList(list, drop.Items) ? DragDropEffects.Move : DragDropEffects.Copy;
        indicate(ShowIndicator(list));
        ScrollNearEdges(list, e.GetPosition(list).Y);
    }

    private static void OnDragLeave(object sender, DragEventArgs e) => HideIndicator((ListBox)sender);

    private static void OnDrop(object sender, DragEventArgs e)
    {
        var list = (ListBox)sender;
        HideIndicator(list);
        if (FindDrop(list, e, out _) is { } drop && GetCommand(list) is { } command && command.CanExecute(drop))
        {
            command.Execute(drop);
            e.Handled = true;
        }
    }

    private static ItemsDrop? FindDrop(ListBox list, DragEventArgs e, out Action<DropIndicatorAdorner> indicate)
    {
        indicate = _ => { };
        if (DragItems.Read(e.Data) is not { Count: > 0 } items)
        {
            return null;
        }

        if (GetDropsAnywhere(list))
        {
            indicate = indicator => indicator.ShowBox(new Rect(list.RenderSize));
            return new ItemsDrop(items, list.Items.Count);
        }

        var point = e.GetPosition(list);
        var row = list.InputHitTest(point) is DependencyObject hit ? ItemsControl.ContainerFromElement(list, hit) as ListBoxItem : null;

        if (GetDropsIntoRows(list) && !IsFromList(list, items))
        {
            return row is null ? null : FindDropInto(list, row, items, out indicate);
        }

        if (row is not null && IsBesideOthers(list, row))
        {
            var isRightHalf = point.X - row.TranslatePoint(default, list).X > row.ActualWidth / 2;
            var edge = row.TranslatePoint(new Point(isRightHalf ? row.ActualWidth : 0, 0), list);
            indicate = indicator => indicator.ShowBox(new Rect(edge.X - (CardLineWidth / 2), edge.Y, CardLineWidth, row.ActualHeight));
            return new ItemsDrop(items, list.ItemContainerGenerator.IndexFromContainer(row) + (isRightHalf ? 1 : 0));
        }

        // Before the row under the pointer, or after it in its lower half.
        if (row is not null)
        {
            var top = row.TranslatePoint(default, list).Y;
            var isLowerHalf = point.Y - top > row.ActualHeight / 2;
            var lineY = isLowerHalf ? top + row.ActualHeight : top;
            indicate = indicator => indicator.ShowLine(lineY);
            return new ItemsDrop(items, list.ItemContainerGenerator.IndexFromContainer(row) + (isLowerHalf ? 1 : 0));
        }

        // Below the last row (or an empty list): append.
        var endY = FindEnd(list);
        indicate = indicator => indicator.ShowLine(endY);
        return new ItemsDrop(items, list.Items.Count);
    }

    private static ItemsDrop FindDropInto(
        ListBox list, ListBoxItem row, IReadOnlyList<object> items, out Action<DropIndicatorAdorner> indicate)
    {
        var bounds = new Rect(row.TranslatePoint(default, list), row.RenderSize);
        indicate = indicator => indicator.ShowBox(bounds);
        var target = list.ItemContainerGenerator.ItemFromContainer(row);
        return new ItemsDrop(items, list.ItemContainerGenerator.IndexFromContainer(row), target);
    }

    private static double FindEnd(ListBox list) =>
        list.Items.Count > 0 && list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) is ListBoxItem { IsVisible: true } last
            ? last.TranslatePoint(new Point(0, last.ActualHeight), list).Y
            : 2;

    // Cards in several columns go to the left or right of each other instead of above or below.
    private static bool IsBesideOthers(ListBox list, ListBoxItem row) =>
        VisualTreeHelper.GetParent(row) is Panel panel && row.ActualWidth <= panel.ActualWidth / 2 && list.Items.Count > 1;

    private static bool IsFromList(ListBox list, IReadOnlyList<object> items) => list.Items.Contains(items[0]);

    private static DropIndicatorAdorner ShowIndicator(ListBox list)
    {
        if (list.GetValue(IndicatorProperty) is DropIndicatorAdorner existing)
        {
            return existing;
        }

        var indicator = new DropIndicatorAdorner(list, (Brush)list.FindResource("AccentBrush"));
        AdornerLayer.GetAdornerLayer(list)?.Add(indicator);
        list.SetValue(IndicatorProperty, indicator);
        return indicator;
    }

    private static void HideIndicator(ListBox list)
    {
        if (list.GetValue(IndicatorProperty) is DropIndicatorAdorner indicator)
        {
            AdornerLayer.GetAdornerLayer(list)?.Remove(indicator);
            list.ClearValue(IndicatorProperty);
        }
    }

    private static void ScrollNearEdges(ListBox list, double y)
    {
        if (VisualTreeSearch.FindDescendant<ScrollViewer>(list) is not { } scroller)
        {
            return;
        }

        if (y < ScrollMargin)
        {
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset - ScrollStep);
        }
        else if (y > list.ActualHeight - ScrollMargin)
        {
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset + ScrollStep);
        }
    }
}
