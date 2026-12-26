using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// The audio picture above the player bar, with what it shows, its colours and a handle to resize it.
/// </summary>
public partial class SoundPicturePanel : UserControl
{
    public SoundPicturePanel()
    {
        InitializeComponent();
    }

    private void OnSeekStarted(object? sender, EventArgs e) => (DataContext as PlayerViewModel)?.BeginSeek();

    private void OnSeekCompleted(object? sender, EventArgs e) => (DataContext as PlayerViewModel)?.CommitSeek();

    private void OnSeekCancelled(object? sender, EventArgs e) => (DataContext as PlayerViewModel)?.CancelSeek();

    private void OnResizeDragDelta(object sender, DragDeltaEventArgs e) =>
        (DataContext as PlayerViewModel)?.Sound.ResizePicture(ActualHeight - e.VerticalChange);

    private void OnResizeDragCompleted(object sender, DragCompletedEventArgs e) =>
        (DataContext as PlayerViewModel)?.Sound.FinishResize();
}
