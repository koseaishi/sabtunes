using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace Sabtunes.App.Views;

/// <summary>
/// Makes a text, a part of one, or anything else a link: text is underlined under the pointer, and a
/// click runs a command. It is no link while the command cannot run.
/// </summary>
/// <remarks>
/// A click on a link does not select or play the row it is in. With Ctrl or Shift held it belongs to the row, and a drag
/// takes the row along as from any other text.
/// </remarks>
public static class TextLink
{
    /// <summary>Identifies the Command attached property.</summary>
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(TextLink), new PropertyMetadata(null, OnCommandChanged));

    /// <summary>Identifies the Parameter attached property.</summary>
    public static readonly DependencyProperty ParameterProperty = DependencyProperty.RegisterAttached(
        "Parameter", typeof(object), typeof(TextLink), new PropertyMetadata(null));

    // Whether the button went down on the link.
    private static readonly DependencyProperty IsPressedProperty = DependencyProperty.RegisterAttached(
        "IsPressed", typeof(bool), typeof(TextLink), new PropertyMetadata(false));

    private static readonly QueryCursorEventHandler PointedHandler = OnPointed;
    private static readonly MouseEventHandler LeftHandler = OnLeft;
    private static readonly MouseButtonEventHandler PressedHandler = OnPressed;
    private static readonly MouseButtonEventHandler ReleasedHandler = OnReleased;

    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

    public static object? GetParameter(DependencyObject element) => element.GetValue(ParameterProperty);

    public static void SetParameter(DependencyObject element, object? value) => element.SetValue(ParameterProperty, value);

    /// <summary>Tells whether a press is for a link instead of the row it is in.</summary>
    /// <param name="source">What was pressed.</param>
    /// <param name="row">The row.</param>
    /// <param name="e">The press.</param>
    /// <returns><see langword="true"/> on a link.</returns>
    internal static bool IsPressOnLink(DependencyObject source, DependencyObject row, MouseEventArgs e)
    {
        for (var node = source; node is not null && node != row; node = VisualTreeSearch.ParentOf(node))
        {
            if (GetCommand(node) is not null)
            {
                return Keyboard.Modifiers == ModifierKeys.None && IsOnLink(node, e);
            }
        }

        return false;
    }

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not IInputElement element)
        {
            return;
        }

        if (e.OldValue is null)
        {
            element.AddHandler(Mouse.QueryCursorEvent, PointedHandler);
            element.AddHandler(Mouse.MouseLeaveEvent, LeftHandler);
            element.AddHandler(UIElement.MouseLeftButtonDownEvent, PressedHandler);
            element.AddHandler(UIElement.MouseLeftButtonUpEvent, ReleasedHandler);
        }
        else if (e.NewValue is null)
        {
            element.RemoveHandler(Mouse.QueryCursorEvent, PointedHandler);
            element.RemoveHandler(Mouse.MouseLeaveEvent, LeftHandler);
            element.RemoveHandler(UIElement.MouseLeftButtonDownEvent, PressedHandler);
            element.RemoveHandler(UIElement.MouseLeftButtonUpEvent, ReleasedHandler);
        }
    }

    // Asked on every move of the pointer.
    private static void OnPointed(object sender, QueryCursorEventArgs e)
    {
        var link = (DependencyObject)sender;
        if (!IsOnLink(link, e))
        {
            link.ClearValue(Inline.TextDecorationsProperty);
            return;
        }

        link.SetValue(Inline.TextDecorationsProperty, TextDecorations.Underline);
        e.Cursor = Cursors.Hand;
        e.Handled = true;
    }

    private static void OnLeft(object sender, MouseEventArgs e)
    {
        var link = (DependencyObject)sender;
        link.ClearValue(Inline.TextDecorationsProperty);
        link.ClearValue(IsPressedProperty);
    }

    private static void OnPressed(object sender, MouseButtonEventArgs e)
    {
        var link = (DependencyObject)sender;
        if (Keyboard.Modifiers == ModifierKeys.None && IsOnLink(link, e))
        {
            link.SetValue(IsPressedProperty, true);
            e.Handled = true;
        }
    }

    private static void OnReleased(object sender, MouseButtonEventArgs e)
    {
        var link = (DependencyObject)sender;
        var isClick = (bool)link.GetValue(IsPressedProperty);
        link.ClearValue(IsPressedProperty);
        if (!isClick || !CanFollow(link))
        {
            return;
        }

        e.Handled = true;
        if (Window.GetWindow(link) is { } window)
        {
            window.PreviewMouseLeftButtonDown -= OnNextPress;
            window.PreviewMouseLeftButtonDown += OnNextPress;
        }

        GetCommand(link)?.Execute(GetParameter(link));
    }

    // Following a link can put something else under the pointer. The second press of a double click must not play it.
    private static void OnNextPress(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount > 1)
        {
            e.Handled = true;
        }
        else
        {
            ((Window)sender).PreviewMouseLeftButtonDown -= OnNextPress;
        }
    }

    private static bool CanFollow(DependencyObject link) => GetCommand(link)?.CanExecute(GetParameter(link)) == true;

    // A text block often fills its column, and beside its letters there is nothing to click.
    private static bool IsOnLink(DependencyObject link, MouseEventArgs e) =>
        CanFollow(link) && (link is not TextBlock text || DragItems.IsOnText(text, e.GetPosition(text)));
}
