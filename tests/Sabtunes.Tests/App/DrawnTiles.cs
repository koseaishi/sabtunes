using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// Where the tiles of the album grid are drawn, which is not where the layout put them while they glide.
/// </summary>
internal static class DrawnTiles
{
    // Still on its way out from under a panel that has just opened.
    public static bool IsBesideTheGrid(ListViewItem tile, ListBox grid) =>
        DrawnCenter(tile, grid).X is var x && (x < 0 || x > grid.ActualWidth);

    private static Point DrawnCenter(ListViewItem tile, ListBox grid) => ((UIElement)VisualTreeHelper.GetChild(tile, 0))
        .TranslatePoint(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2), grid);

    public static bool IsDrawn(ListViewItem tile, ListBox grid)
    {
        var isDrawn = false;
        VisualTreeHelper.HitTest(
            grid,
            null,
            hit =>
            {
                isDrawn |= ItemsControl.ContainerFromElement(grid, hit.VisualHit) == tile;
                return isDrawn ? HitTestResultBehavior.Stop : HitTestResultBehavior.Continue;
            },
            new PointHitTestParameters(DrawnCenter(tile, grid)));
        return isDrawn;
    }

    // Where the tiles in view are drawn in the window.
    public static Dictionary<object, Point> PlacesIn(MainWindow window) => OffScreen.Descendants<ListViewItem>(window.AlbumGrid)
        .Where(tile => IsDrawn(tile, window.AlbumGrid))
        .ToDictionary(tile => tile.DataContext, tile => ((UIElement)VisualTreeHelper.GetChild(tile, 0)).TranslatePoint(default, window));

    public static double LargestShift(ListBox grid) => OffScreen.Descendants<ListViewItem>(grid)
        .Max(tile => ((UIElement)VisualTreeHelper.GetChild(tile, 0)).TranslatePoint(default, tile) is var shift ? ((Vector)shift).Length : 0);
}
