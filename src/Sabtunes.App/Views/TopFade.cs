using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Lets what scrolls out of a list at the top fade away instead of being cut off. The fade is always there; the list leaves
/// <see cref="RoomProperty">room</see> above its first tiles, so that they rest where it is all but over.
/// </summary>
public static class TopFade
{
    /// <summary>Identifies the Height attached property, for a list: how high the fade is, or 0 for none.</summary>
    public static readonly DependencyProperty HeightProperty = DependencyProperty.RegisterAttached(
        "Height", typeof(double), typeof(TopFade), new PropertyMetadata(0d, OnHeightChanged));

    /// <summary>
    /// Identifies the Room attached property, for a list of tiles: what stays free above them when they are not divided into
    /// groups. It scrolls away with them. Inherited, so that the template of the group's header finds it.
    /// </summary>
    public static readonly DependencyProperty RoomProperty = DependencyProperty.RegisterAttached(
        "Room", typeof(double), typeof(TopFade), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.Inherits));

    public static double GetHeight(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(HeightProperty);
    }

    public static void SetHeight(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(HeightProperty, value);
    }

    public static double GetRoom(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(RoomProperty);
    }

    public static void SetRoom(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(RoomProperty, value);
    }

    private static void OnHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ItemsControl list)
        {
            return;
        }

        // Also raised by the first layout. Only then is there something to fade, in a list that was hidden until now.
        list.RemoveHandler(ScrollViewer.ScrollChangedEvent, (ScrollChangedEventHandler)OnScrollChanged);
        list.AddHandler(ScrollViewer.ScrollChangedEvent, (ScrollChangedEventHandler)OnScrollChanged);
        if (VisualTreeSearch.FindDescendant<ScrollContentPresenter>(list) is { } content)
        {
            content.OpacityMask = CreateFade(GetHeight(list));
        }
    }

    private static void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // On the content alone: the scroll bar stays whole.
        if (sender is ItemsControl list && e.OriginalSource is ScrollViewer scroller && scroller.TemplatedParent == list
            && VisualTreeSearch.FindDescendant<ScrollContentPresenter>(scroller) is { OpacityMask: null } content)
        {
            content.OpacityMask = CreateFade(GetHeight(list));
        }
    }

    // Slow at first and slower still at the end, where the tiles at rest begin.
    private static LinearGradientBrush? CreateFade(double height)
    {
        if (height <= 0)
        {
            return null;
        }

        var fade = new LinearGradientBrush(
            [
                new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0),
                new GradientStop(Color.FromArgb(0x1E, 0, 0, 0), 0.2),
                new GradientStop(Color.FromArgb(0x6E, 0, 0, 0), 0.4),
                new GradientStop(Color.FromArgb(0xC4, 0, 0, 0), 0.6),
                new GradientStop(Color.FromArgb(0xF6, 0, 0, 0), 0.8),
                new GradientStop(Color.FromArgb(0xFF, 0, 0, 0), 1),
            ],
            default,
            new Point(0, height))
        {
            MappingMode = BrushMappingMode.Absolute,
        };
        fade.Freeze();
        return fade;
    }
}
