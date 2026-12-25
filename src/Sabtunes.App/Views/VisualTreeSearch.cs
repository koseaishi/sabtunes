using System.Windows;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Finds the parts of a control that its template created.
/// </summary>
internal static class VisualTreeSearch
{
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
}
