using System.Windows.Controls;

namespace Sabtunes.App.Views;

/// <summary>
/// What a context menu was opened for.
/// </summary>
internal static class MenuSelection
{
    /// <summary>Gets the one item a menu was opened on, if it says so in its <c>Tag</c>, or else the selected items of the
    /// list it belongs to, in display order.</summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The items; empty when it does not belong to a list.</returns>
    public static object[] Of(ContextMenu menu) => menu switch
    {
        { Tag: { } item } => [item],
        { PlacementTarget: ListBox list } => list.Items.Cast<object>().Where(list.SelectedItems.Contains).ToArray(),
        _ => [],
    };
}
