using System.Windows.Controls;

namespace Sabtunes.App.Views;

/// <summary>
/// What a context menu was opened for.
/// </summary>
internal static class MenuSelection
{
    /// <summary>Gets the selected items of the list a menu belongs to, in display order.</summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The items; empty when it does not belong to a list.</returns>
    public static object[] Of(ContextMenu menu) => menu.PlacementTarget is ListBox list
        ? list.Items.Cast<object>().Where(list.SelectedItems.Contains).ToArray()
        : [];
}
