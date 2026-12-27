using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// The pinned albums and playlists in the top bar.
/// </summary>
public partial class PinBar : UserControl
{
    public PinBar()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is PinsViewModel old)
        {
            old.Pinned -= OnPinned;
        }

        if (e.NewValue is PinsViewModel pins)
        {
            pins.Pinned += OnPinned;
        }
    }

    // New pins are at the end, which can be out of view. They are laid out before this runs.
    private void OnPinned(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Scroller.ScrollToRightEnd);

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset - e.Delta);
        e.Handled = true;
    }
}
