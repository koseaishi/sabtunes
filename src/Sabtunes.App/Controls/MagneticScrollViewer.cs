using System.Diagnostics;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Sabtunes.App.Controls;

/// <summary>
/// The scroll viewer of a list that rests with one row, <see cref="RestingRowsPanel.RestItemProperty"/>, at the top.
/// Scrolling back to that place catches there, and a new row to rest at glides to the top.
/// </summary>
public sealed class MagneticScrollViewer : SmoothScrollViewer
{
    private static readonly TimeSpan ReleaseCheckInterval = TimeSpan.FromMilliseconds(50);

    private readonly RestMagnet _magnet = new();

    // Runs while a return waits for the mouse button. Polled, because the release can go to any other element.
    private readonly DispatcherTimer _untilReleased;

    public MagneticScrollViewer()
    {
        _untilReleased = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = ReleaseCheckInterval };
        _untilReleased.Tick += (_, _) => GlideToRestWhenReleased();
        Unloaded += (_, _) => _untilReleased.Stop();
    }

    /// <summary>Gets or sets how to ask whether the mouse button is down; replaced in tests, which have no mouse.</summary>
    internal Func<bool> IsMousePressed { get; set; } = () => Mouse.LeftButton == MouseButtonState.Pressed;

    private RestingRowsPanel? Rows => ScrollInfo as RestingRowsPanel;

    /// <summary>Glides to the resting place once the list has laid out its rows.</summary>
    internal void ReturnToRest() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, GlideToRestWhenReleased);

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        // The user has moved on; do not pull the list back later.
        _untilReleased.Stop();
        base.OnMouseWheel(e);
    }

    protected override double FindWheelTarget(double start, double movement) => Rows is { } rows
        ? _magnet.FindTarget(start, movement, rows.RestOffset, rows.RowHeight, Stopwatch.GetElapsedTime(0))
        : base.FindWheelTarget(start, movement);

    protected override double MeasureRowHeight(int rowCount) => Rows?.RowHeight ?? base.MeasureRowHeight(rowCount);

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnLostMouseCapture(e);

        // Let go of the scroll bar close to the resting place.
        if (e.OriginalSource is Thumb && Rows is { } rows && RestMagnet.IsInReach(VerticalOffset, rows.RestOffset, rows.RowHeight))
        {
            GlideTo(rows.RestOffset);
        }
    }

    // Not while a row is being dragged or a box drawn: the list would slip away under the pointer. The second press
    // of a double-click can also still be down when the song it started arrives here.
    private void GlideToRestWhenReleased()
    {
        if (IsMousePressed())
        {
            _untilReleased.Start();
            return;
        }

        _untilReleased.Stop();
        if (Rows is { } rows)
        {
            GlideTo(rows.RestOffset);
        }
    }
}
