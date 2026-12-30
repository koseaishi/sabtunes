using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Sabtunes.App.Views;

/// <summary>
/// The small window: the cover, the song, the band and how far it is. Under the pointer also what it takes to control the song and
/// the window.
/// </summary>
public partial class CompactPlayer : UserControl
{
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(120));

    public CompactPlayer() => InitializeComponent();

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        ShowControls(true);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ShowControls(false);
    }

    // The buttons and the seek bar keep their clicks to themselves.
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            Window.GetWindow(this)?.DragMove();
        }
    }

    private void ShowControls(bool isShown)
    {
        Controls.IsHitTestVisible = isShown;
        Names.IsHitTestVisible = !isShown;
        Fade(Controls, isShown ? 1 : 0);
        Fade(Names, isShown ? 0 : 1);
    }

    private void Fade(UIElement element, double opacity)
    {
        var from = element.Opacity;
        element.BeginAnimation(OpacityProperty, null);
        element.Opacity = opacity;
        if (Motion.IsWanted(this))
        {
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(from, opacity, FadeDuration, FillBehavior.Stop));
        }
    }
}
