using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// The names of the columns above a playlist's songs. Dragging a line between two of them moves only that line.
/// </summary>
public partial class PlaylistColumns : UserControl
{
    // From the start of the drag, so that rounding cannot add up while other columns change.
    private double _titleWidth;

    public PlaylistColumns()
    {
        InitializeComponent();
    }

    private PanelLayoutViewModel? Layout => DataContext as PanelLayoutViewModel;

    // As on screen: the pointer's distance is measured from there too, also when it moves twice before the next layout.
    private PlaylistColumnWidths Widths =>
        new(TitleColumn.ActualWidth, AlbumColumn.ActualWidth, PlaysColumn.ActualWidth, LengthColumn.ActualWidth);

    private void OnDragStarted(object sender, DragStartedEventArgs e) => _titleWidth = TitleColumn.ActualWidth;

    private void OnAlbumEdgeDragDelta(object sender, DragDeltaEventArgs e) =>
        Layout?.MovePlaylistAlbumEdge(Widths, e.HorizontalChange);

    private void OnPlaysEdgeDragDelta(object sender, DragDeltaEventArgs e) =>
        Layout?.MovePlaylistPlaysEdge(Widths with { Title = _titleWidth }, e.HorizontalChange);

    private void OnLengthEdgeDragDelta(object sender, DragDeltaEventArgs e) =>
        Layout?.MovePlaylistLengthEdge(Widths, e.HorizontalChange);

    private void OnDragCompleted(object sender, DragCompletedEventArgs e) => Layout?.FinishResize();
}
