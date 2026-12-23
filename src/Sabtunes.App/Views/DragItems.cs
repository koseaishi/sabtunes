using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Lets the items of a list be dragged out (to the queue). Drags the selected items when the press was on one
/// of them, otherwise just the pressed item.
/// </summary>
public static class DragItems
{
    /// <summary>The data format; the data is an <c>object[]</c> of the dragged items' view models.</summary>
    public const string DataFormat = "Sabtunes.Items";

    /// <summary>Identifies the IsEnabled attached property.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(DragItems), new PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly DependencyProperty PressProperty = DependencyProperty.RegisterAttached(
        "Press", typeof(PressState), typeof(DragItems));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Reads the dragged items from drag data.</summary>
    /// <param name="data">The drag data.</param>
    /// <returns>The items, or <see langword="null"/> when the data is not ours.</returns>
    public static IReadOnlyList<object>? Read(IDataObject data) =>
        data?.GetDataPresent(DataFormat) == true ? data.GetData(DataFormat) as object[] : null;

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            list.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            list.PreviewMouseMove += OnPreviewMouseMove;
            list.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
        }
        else
        {
            list.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            list.PreviewMouseMove -= OnPreviewMouseMove;
            list.PreviewMouseLeftButtonUp -= OnPreviewMouseLeftButtonUp;
        }
    }

    private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox)sender;
        var source = e.OriginalSource as DependencyObject;

        // Presses on the scrollbar, in a text box (inline rename) or between items start no drag.
        if (source is null || FindAncestor<ScrollBar>(source, list) is not null || FindAncestor<TextBoxBase>(source, list) is not null
            || ItemsControl.ContainerFromElement(list, source) is not ListBoxItem container)
        {
            list.ClearValue(PressProperty);
            return;
        }

        // A plain press on one of several selected rows would collapse the selection before a drag could start.
        // Hold that back: a drag takes all of them, a click without dragging selects just that row on release.
        var keepsSelection = container.IsSelected && Keyboard.Modifiers == ModifierKeys.None
            && e.ClickCount == 1 && list.SelectedItems.Count > 1;
        if (keepsSelection)
        {
            e.Handled = true;
            container.Focus();
        }

        var item = list.ItemContainerGenerator.ItemFromContainer(container);
        list.SetValue(PressProperty, new PressState(e.GetPosition(list), item, keepsSelection));
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        var list = (ListBox)sender;
        if (list.GetValue(PressProperty) is not PressState press || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var offset = e.GetPosition(list) - press.Point;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        list.ClearValue(PressProperty);
        var items = list.SelectedItems.Contains(press.Item)
            ? list.Items.Cast<object>().Where(list.SelectedItems.Contains).ToArray()
            : [press.Item];
        DragDrop.DoDragDrop(list, new DataObject(DataFormat, items), DragDropEffects.Copy | DragDropEffects.Move);
    }

    private static void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox)sender;
        if (list.GetValue(PressProperty) is PressState { KeepsSelection: true } press)
        {
            list.SelectedItem = press.Item;
        }

        list.ClearValue(PressProperty);
    }

    private static T? FindAncestor<T>(DependencyObject start, DependencyObject stop)
        where T : DependencyObject
    {
        for (var node = start; node is not null && node != stop; node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node))
        {
            if (node is T match)
            {
                return match;
            }
        }

        return null;
    }

    private sealed record PressState(Point Point, object Item, bool KeepsSelection);
}
