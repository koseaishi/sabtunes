using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Controls;

/// <summary>
/// The main window's panels side by side. They have the widths the user gave them while there is room. In a narrower window
/// the album panel gives way first, then the right panel and last the playlists, so that nothing goes past the window's edge.
/// </summary>
public sealed class PanelsGrid : Grid
{
    private static readonly double SmallestPlaylists = ThemeCatalog.Get(ThemeKeys.LibraryPanelWidth).Minimum;
    private static readonly double SmallestAlbum = ThemeCatalog.Get(ThemeKeys.AlbumPanelWidth).Minimum;
    private static readonly double SmallestRight = ThemeCatalog.Get(ThemeKeys.RightPanelWidth).Minimum;

    private Parts? _parts;

    /// <summary>Tells which of the children are the panels.</summary>
    /// <param name="parts">The panels.</param>
    public void Attach(Parts parts)
    {
        _parts = parts;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (_parts is not null && !double.IsInfinity(constraint.Width))
        {
            LimitPanels(_parts, constraint.Width);
        }

        return base.MeasureOverride(constraint);
    }

    private static double WidthOf(FrameworkElement panel) => panel.Visibility == Visibility.Visible ? panel.Width : 0;

    private void LimitPanels(Parts parts, double width)
    {
        var room = width - parts.Middle.MinWidth - MeasureEdges();
        var playlists = WidthOf(parts.Playlists);
        var album = WidthOf(parts.Album);
        var right = parts.Right.Width.Value;

        parts.Playlists.MaxWidth = Math.Max(SmallestPlaylists, room - Math.Min(album, SmallestAlbum) - Math.Min(right, SmallestRight));
        room -= Math.Min(playlists, parts.Playlists.MaxWidth);
        parts.Right.MaxWidth = Math.Max(SmallestRight, room - Math.Min(album, SmallestAlbum));
        room -= Math.Min(right, parts.Right.MaxWidth);
        room = Math.Max(SmallestAlbum, room);
        if (parts.Album.MaxWidth != room)
        {
            parts.Album.MaxWidth = room;

            // What is around it would keep its old size until the next pass, and the album grid be laid out twice.
            (VisualTreeHelper.GetParent(parts.Album) as UIElement)?.InvalidateMeasure();
        }
    }

    private double MeasureEdges()
    {
        var width = 0d;
        foreach (UIElement child in InternalChildren)
        {
            if (child is ResizeEdge)
            {
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width += child.DesiredSize.Width;
            }
        }

        return width;
    }

    /// <summary>The panels, and the column between them that takes what is left.</summary>
    /// <param name="Playlists">The playlists at the left.</param>
    /// <param name="Album">The album beside them.</param>
    /// <param name="Middle">The column with the page.</param>
    /// <param name="Right">The column of the right panel.</param>
    public sealed record Parts(FrameworkElement Playlists, FrameworkElement Album, ColumnDefinition Middle, ColumnDefinition Right);
}
