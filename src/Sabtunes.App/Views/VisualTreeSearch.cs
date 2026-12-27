using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Finds elements above and below others on the screen, such as the parts a control's template created.
/// </summary>
internal static class VisualTreeSearch
{
    private const double RoundingSlack = 0.5;

    /// <summary>Gets the first element of a type below another one, depth first.</summary>
    /// <typeparam name="T">The type to look for.</typeparam>
    /// <param name="parent">Where to start; not itself a candidate.</param>
    /// <returns>The element, or <see langword="null"/> when there is none.</returns>
    public static T? FindDescendant<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? FindDescendant<T>(child)) is { } match)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>Gets every element of a type below another one, without looking inside those it finds.</summary>
    /// <typeparam name="T">The type to look for.</typeparam>
    /// <param name="parent">Where to start; not itself a candidate.</param>
    /// <returns>The elements, depth first.</returns>
    public static IEnumerable<T> FindDescendants<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                yield return match;
                continue;
            }

            foreach (var nested in FindDescendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    /// <summary>Finds the first row or tile that is not cut off at the top.</summary>
    /// <param name="list">The list.</param>
    /// <param name="top">Where the visible part starts, below anything that covers the list.</param>
    /// <returns>The container, or <see langword="null"/> when nothing is shown.</returns>
    public static ListBoxItem? FindFirstInView(ListBox list, double top = 0) => FindDescendants<ListBoxItem>(list)
        .Where(item => item.IsVisible)
        .Select(item => (Item: item, Place: item.TranslatePoint(default, list)))
        .Where(candidate => candidate.Place.Y >= top - RoundingSlack && candidate.Place.Y < list.ActualHeight)
        .OrderBy(candidate => Math.Round(candidate.Place.Y))
        .ThenBy(candidate => candidate.Place.X)
        .Select(candidate => candidate.Item)
        .FirstOrDefault();

    /// <summary>Finds the closest element of a type at or above an element.</summary>
    /// <typeparam name="T">The type to find.</typeparam>
    /// <param name="start">Where to start; text inside a text block works too.</param>
    /// <param name="stop">Where to give up, or <see langword="null"/> for the top.</param>
    /// <returns>The element, or <see langword="null"/> when there is none.</returns>
    public static T? FindAncestor<T>(DependencyObject start, DependencyObject? stop = null)
        where T : DependencyObject
    {
        for (var node = start; node is not null && node != stop; node = ParentOf(node))
        {
            if (node is T match)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>Tells whether an element is another one or somewhere below it.</summary>
    /// <param name="element">The element; text inside a text block works too.</param>
    /// <param name="container">The element it may be in.</param>
    /// <returns>Whether it is inside.</returns>
    public static bool IsInside(DependencyObject element, DependencyObject container)
    {
        for (var node = element; node is not null; node = ParentOf(node))
        {
            if (node == container)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the element right above another.</summary>
    /// <param name="node">The element.</param>
    /// <returns>Its parent, or <see langword="null"/> at the top.</returns>
    /// <remarks>
    /// Text pieces such as a highlighted Run are not visuals: asking the visual tree for their parent throws.
    /// </remarks>
    public static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node)
            : LogicalTreeHelper.GetParent(node);
}
