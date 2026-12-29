using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Sabtunes.App.Views;

/// <summary>
/// Lets a page make room for the panel on its left step by step, and take the room back, with the panel sliding along.
/// </summary>
/// <remarks>
/// The page really gets narrower in each frame, so its columns move together. That is fine for the few rows of a list in
/// view; a grid of albums glides its tiles instead.
/// </remarks>
internal sealed class PagePush
{
    private static readonly Duration PushDuration = new(TimeSpan.FromMilliseconds(220));

    private readonly Window _window;
    private readonly FrameworkElement _panel;
    private readonly FrameworkElement _page;
    private readonly UIElement _rows;
    private readonly TranslateTransform _slide = new();

    /// <summary>Starts following the panel.</summary>
    /// <param name="window">The window holding both.</param>
    /// <param name="panel">The panel. What holds it has to cut off what sticks out.</param>
    /// <param name="page">The page right of it.</param>
    /// <param name="rows">The list on the page. While it is hidden, nothing is pushed.</param>
    public PagePush(Window window, FrameworkElement panel, FrameworkElement page, UIElement rows)
    {
        _window = window;
        _panel = panel;
        _page = page;
        _rows = rows;
        _panel.RenderTransform = _slide;
        _panel.IsVisibleChanged += OnPanelVisibleChanged;
    }

    private void OnPanelVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Also raised when the whole window appears or goes.
        if (!_window.IsLoaded || !_window.IsVisible || !_rows.IsVisible || !SystemParameters.ClientAreaAnimation)
        {
            Stop();
            return;
        }

        // Not laid out again yet, so this is where the page is on screen, also in the middle of a push.
        var left = LeftOfPage();

        // Normal priority runs before the next frame is drawn.
        _window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => PushFrom(left));
    }

    private void PushFrom(double left)
    {
        Stop();
        _window.UpdateLayout();
        var distance = left - LeftOfPage();
        if (distance == 0 || !_page.IsVisible)
        {
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        _page.BeginAnimation(
            FrameworkElement.MarginProperty,
            new ThicknessAnimation(new Thickness(distance, 0, 0, 0), default, PushDuration, FillBehavior.Stop) { EasingFunction = ease });
        _slide.BeginAnimation(
            TranslateTransform.XProperty, new DoubleAnimation(distance, 0, PushDuration, FillBehavior.Stop) { EasingFunction = ease });
    }

    private void Stop()
    {
        _page.BeginAnimation(FrameworkElement.MarginProperty, null);
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
    }

    private double LeftOfPage() => _page.TranslatePoint(default, (UIElement)_page.Parent).X;
}
