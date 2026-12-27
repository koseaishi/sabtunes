using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;

namespace Sabtunes.App.Views;

/// <summary>
/// Pointer handling for lists. A press on an item's text or cover drags items out (to the queue, a playlist):
/// the selected items when the press was on one of them, otherwise just the pressed item. A press anywhere else
/// (the empty part of a row, between tiles, below the last row) and a drag draws a selection box instead.
/// </summary>
public static class DragItems
{
    /// <summary>The data format; the data is an <c>object[]</c> of the dragged items' view models.</summary>
    public const string DataFormat = "Sabtunes.Items";

    /// <summary>Identifies the IsEnabled attached property.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(DragItems), new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>
    /// Identifies the Grip attached property: marks an element (such as a cover placeholder) that drags its item
    /// like text and covers do.
    /// </summary>
    public static readonly DependencyProperty GripProperty = DependencyProperty.RegisterAttached(
        "Grip", typeof(bool), typeof(DragItems), new PropertyMetadata(false));

    /// <summary>
    /// Identifies the ClearsOnEmptyClick attached property: whether a click on empty space (not a drag) clears the
    /// selection. On by default; the album grid keeps a single clicked album, which is the open one. Several items, or
    /// those picked with a box, are always cleared.
    /// </summary>
    public static readonly DependencyProperty ClearsOnEmptyClickProperty = DependencyProperty.RegisterAttached(
        "ClearsOnEmptyClick", typeof(bool), typeof(DragItems), new PropertyMetadata(true));

    /// <summary>
    /// Identifies the IsBoxSelecting attached property: true while a selection box is being dragged, so a view
    /// model can tell box selection from clicks (bind it one way to source).
    /// </summary>
    public static readonly DependencyProperty IsBoxSelectingProperty = DependencyProperty.RegisterAttached(
        "IsBoxSelecting", typeof(bool), typeof(DragItems), new PropertyMetadata(false));

    /// <summary>
    /// Identifies the ClickCommand attached property: run with the item on a plain click (no drag, no Ctrl or
    /// Shift), even when the click does not change the selection.
    /// </summary>
    public static readonly DependencyProperty ClickCommandProperty = DependencyProperty.RegisterAttached(
        "ClickCommand", typeof(ICommand), typeof(DragItems), new PropertyMetadata(null));

    private static readonly MouseButtonEventHandler ItemPressedHandler = OnItemPressed;

    // How far past the end of a line of text a press still counts as on the text.
    private const double TextSlack = 3;

    private static readonly DependencyProperty PressProperty = DependencyProperty.RegisterAttached(
        "Press", typeof(PressState), typeof(DragItems));

    // Whether the selection was made with a box.
    private static readonly DependencyProperty IsBoxedProperty = DependencyProperty.RegisterAttached(
        "IsBoxed", typeof(bool), typeof(DragItems), new PropertyMetadata(false));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static bool GetGrip(DependencyObject element) => (bool)element.GetValue(GripProperty);

    public static void SetGrip(DependencyObject element, bool value) => element.SetValue(GripProperty, value);

    public static bool GetIsBoxSelecting(DependencyObject element) => (bool)element.GetValue(IsBoxSelectingProperty);

    public static void SetIsBoxSelecting(DependencyObject element, bool value) => element.SetValue(IsBoxSelectingProperty, value);

    public static ICommand? GetClickCommand(DependencyObject element) => (ICommand?)element.GetValue(ClickCommandProperty);

    public static void SetClickCommand(DependencyObject element, ICommand? value) => element.SetValue(ClickCommandProperty, value);

    public static bool GetClearsOnEmptyClick(DependencyObject element) => (bool)element.GetValue(ClearsOnEmptyClickProperty);

    public static void SetClearsOnEmptyClick(DependencyObject element, bool value) => element.SetValue(ClearsOnEmptyClickProperty, value);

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
            list.AddHandler(UIElement.MouseLeftButtonDownEvent, ItemPressedHandler, handledEventsToo: true);
            list.PreviewMouseMove += OnPreviewMouseMove;
            list.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
            list.SelectionChanged += OnSelectionChanged;
        }
        else
        {
            list.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            list.RemoveHandler(UIElement.MouseLeftButtonDownEvent, ItemPressedHandler);
            list.PreviewMouseMove -= OnPreviewMouseMove;
            list.PreviewMouseLeftButtonUp -= OnPreviewMouseLeftButtonUp;
            list.SelectionChanged -= OnSelectionChanged;
        }
    }

    private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox)sender;
        var source = e.OriginalSource as DependencyObject;
        list.ClearValue(PressProperty);

        // Presses on the scrollbar or in a text box (inline rename) are theirs.
        if (source is null || VisualTreeSearch.FindAncestor<ScrollBar>(source, list) is not null || VisualTreeSearch.FindAncestor<TextBoxBase>(source, list) is not null)
        {
            return;
        }

        var container = ItemsControl.ContainerFromElement(list, source) as ListBoxItem;
        var item = container is null ? null : ItemsControl.ItemsControlFromItemContainer(container)?.ItemContainerGenerator.ItemFromContainer(container);
        var point = e.GetPosition(list);

        // A link in the text takes the click; a drag from there still takes the item along.
        var isOnLink = container is not null && TextLink.IsPressOnLink(source, container, e);

        if (container is null || item is null || !(isOnLink || IsOnContent(source, container, e)))
        {
            // Empty space: the list still handles the click itself (selecting the row), a drag draws a box.
            var canBox = list.SelectionMode != SelectionMode.Single;
            list.SetValue(PressProperty, new PressState(point, item, KeepsSelection: false, Box: canBox ? BoxPress.Pending : BoxPress.None));
            return;
        }

        // A plain press on one of several selected rows would collapse the selection before a drag could start.
        // Hold that back: a drag takes all of them, a click without dragging selects just that row on release.
        var keepsSelection = container.IsSelected && Keyboard.Modifiers == ModifierKeys.None
            && e.ClickCount == 1 && list.SelectedItems.Count > 1 && !isOnLink;
        if (keepsSelection)
        {
            e.Handled = true;
            container.Focus();
        }

        list.SetValue(PressProperty, new PressState(point, item, keepsSelection, BoxPress.None, isOnLink));
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        var list = (ListBox)sender;
        if (BoxSelection.IsActive(list))
        {
            BoxSelection.Update(list, e.GetPosition(list));
            e.Handled = true;
            return;
        }

        if (list.GetValue(PressProperty) is not PressState press || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        // While the button is held, moves are ours: the list's own drag-to-select would otherwise pick whatever
        // lies under the pointer, also when the items slide under a still mouse (the album panel opening on a
        // click narrows the grid and moves its tiles). Box selection takes its place.
        e.Handled = true;
        var offset = e.GetPosition(list) - press.Point;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        list.ClearValue(PressProperty);
        if (press.Box == BoxPress.Pending)
        {
            BoxSelection.Begin(list, press.Point);
            BoxSelection.Update(list, e.GetPosition(list));
            return;
        }

        if (press.Box == BoxPress.None && press.Item is { } pressed)
        {
            var items = list.SelectedItems.Contains(pressed)
                ? list.Items.Cast<object>().Where(list.SelectedItems.Contains).ToArray()
                : [pressed];
            DragDrop.DoDragDrop(list, new DataObject(DataFormat, items), DragDropEffects.Copy | DragDropEffects.Move);
        }
    }

    // After the list has handled a press on an item, which selects it and captures the mouse to the list. While
    // the list holds the mouse, every item the pointer enters gets selected, also items that slide under a
    // still pointer (the album panel opening on a click narrows the grid and moves its tiles). Holding the mouse
    // on the pressed item instead stops that; moves and the release still bubble up to the list.
    private static void OnItemPressed(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox)sender;
        if (Mouse.Captured == list && !BoxSelection.IsActive(list) && list.GetValue(PressProperty) is PressState
            && e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(list, source) is ListBoxItem item)
        {
            item.CaptureMouse();
        }
    }

    private static void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox)sender;
        if (Mouse.Captured is ListBoxItem held && list.IsAncestorOf(held))
        {
            held.ReleaseMouseCapture();
        }

        if (BoxSelection.IsActive(list))
        {
            BoxSelection.End(list);
            list.ClearValue(PressProperty);
            return;
        }

        if (list.GetValue(PressProperty) is PressState press)
        {
            if (press.KeepsSelection)
            {
                list.SelectedItem = press.Item;
            }
            else if (press.Item is null && press.Box == BoxPress.Pending && Keyboard.Modifiers == ModifierKeys.None
                && (GetClearsOnEmptyClick(list) || list.SelectedItems.Count > 1 || (bool)list.GetValue(IsBoxedProperty)))
            {
                // A click on empty space, as in Explorer. Like the box itself it leaves the album panel as it is.
                SetIsBoxSelecting(list, true);
                try
                {
                    list.UnselectAll();
                }
                finally
                {
                    SetIsBoxSelecting(list, false);
                }
            }

            if (press.Item is { } clicked && !press.IsOnLink && Keyboard.Modifiers == ModifierKeys.None)
            {
                // It may have been picked with a box before, and clicking it did not change the selection.
                list.ClearValue(IsBoxedProperty);
                if (GetClickCommand(list) is { } command && command.CanExecute(clicked))
                {
                    command.Execute(clicked);
                }
            }
        }

        list.ClearValue(PressProperty);
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var list = (ListBox)sender;
        list.SetValue(IsBoxedProperty, GetIsBoxSelecting(list));
    }

    // Whether the press was on what the item shows (its text or a cover) rather than empty space around it.
    private static bool IsOnContent(DependencyObject source, ListBoxItem container, MouseButtonEventArgs e)
    {
        for (var node = source; node is not null && node != container; node = VisualTreeSearch.ParentOf(node))
        {
            switch (node)
            {
                case Image:
                    return true;
                case TextBlock text:
                    return IsOnText(text, e.GetPosition(text));
            }

            if (GetGrip(node))
            {
                return true;
            }
        }

        return false;
    }

    // A text block often fills its column; only the letters count, not the space after them.
    internal static bool IsOnText(TextBlock text, Point point)
    {
        if (string.IsNullOrEmpty(text.Text) && text.Inlines.Count == 0)
        {
            return false;
        }

        var first = text.ContentStart.GetCharacterRect(LogicalDirection.Forward);
        var last = text.ContentEnd.GetCharacterRect(LogicalDirection.Backward);

        // Wrapped text covers its whole box.
        if (last.Top > first.Top + 1)
        {
            return true;
        }

        var left = Math.Max(0, Math.Min(first.Left, last.Left)) - TextSlack;
        var right = Math.Min(text.ActualWidth, Math.Max(first.Right, last.Right)) + TextSlack;
        return point.X >= left && point.X <= right;
    }

    private enum BoxPress
    {
        /// <summary>The press was on an item's content: a drag moves items.</summary>
        None,

        /// <summary>The press was on empty space: a drag draws a selection box.</summary>
        Pending,
    }

    private sealed record PressState(Point Point, object? Item, bool KeepsSelection, BoxPress Box, bool IsOnLink = false);
}
