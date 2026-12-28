using System.Windows.Controls;
using System.Windows.Data;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// How groups of equally large tiles are laid out in a list. The height of every group follows from it, also of those
/// that were never in view.
/// </summary>
/// <param name="Width">The width of a group.</param>
/// <param name="TileWidth">A tile's width.</param>
/// <param name="TileHeight">A tile's height.</param>
/// <param name="HeaderHeight">The height of a group's header.</param>
internal sealed record TileGroupLayout(double Width, double TileWidth, double TileHeight, double HeaderHeight)
{
    private int Columns => Math.Max(1, (int)(Width / TileWidth));

    /// <summary>Tells whether every group is as high in another layout.</summary>
    /// <param name="other">The other layout.</param>
    public bool HasSameHeights(TileGroupLayout? other) =>
        other is not null && Columns == other.Columns && TileHeight == other.TileHeight && HeaderHeight == other.HeaderHeight;

    /// <summary>Finds a group's height.</summary>
    /// <param name="group">The group.</param>
    public double HeightOf(CollectionViewGroup group) =>
        HeaderHeight + (Math.Ceiling((double)group.ItemCount / Columns) * TileHeight);

    /// <summary>Reads the layout from a group that has been laid out.</summary>
    /// <param name="list">The list.</param>
    /// <returns>The layout, or null if no group has been laid out.</returns>
    public static TileGroupLayout? Read(ItemsControl list)
    {
        // Not simply the first one in the tree, which may be left over from another layout.
        foreach (var group in list.Items.Groups ?? Enumerable.Empty<object>())
        {
            if (list.ItemContainerGenerator.ContainerFromItem(group) is GroupItem { IsVisible: true } container
                && VisualTreeSearch.FindDescendant<ItemsPresenter>(container) is { ActualWidth: > 0 } tiles
                && VisualTreeSearch.FindDescendant<ListBoxItem>(container) is { ActualWidth: > 0 } tile)
            {
                var header = VisualTreeSearch.FindDescendant<StickyHeader>(container)?.ActualHeight ?? 0;
                return new TileGroupLayout(tiles.ActualWidth, tile.ActualWidth, tile.ActualHeight, header);
            }
        }

        return null;
    }
}
