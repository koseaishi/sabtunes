using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Brings the page with the playing song in: out of the right panel after its edge was dragged, else by fading.
/// </summary>
internal sealed class NowPlayingReveal
{
    private static readonly Duration SlideDuration = new(TimeSpan.FromMilliseconds(260));
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(140));

    private readonly FrameworkElement _page;
    private readonly NowPlayingPageViewModel _viewModel;
    private readonly TranslateTransform _slide = new();

    // Where the panel's edge was let go, until the page has come from there.
    private double? _from;

    public NowPlayingReveal(FrameworkElement page, NowPlayingPageViewModel viewModel)
    {
        _page = page;
        _viewModel = viewModel;
        _page.RenderTransform = _slide;
        _page.IsVisibleChanged += OnVisibleChanged;
    }

    /// <summary>Lets the page come out of the panel the next time it opens.</summary>
    /// <param name="left">The panel's edge, from the page's left.</param>
    public void ComeFrom(double left) => _from = left;

    /// <summary>The panel's edge was let go without opening the page.</summary>
    public void ComeFromNowhere() => _from = null;

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // A closed page is visible for a moment too, while the window is new and its bindings are not there yet. Taking the
        // keyboard then would take it from the program that has it.
        if (!_page.IsVisible || !_viewModel.IsOpen)
        {
            return;
        }

        // The lists behind the page must not keep getting the arrow keys.
        _page.Focus();
        var from = _from;
        _from = null;
        if (!Motion.IsWanted(_page))
        {
            return;
        }

        if (from is { } left)
        {
            var slide = new DoubleAnimation(left, 0, SlideDuration, FillBehavior.Stop) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            _slide.BeginAnimation(TranslateTransform.XProperty, slide);
        }
        else
        {
            _page.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, FadeDuration, FillBehavior.Stop));
        }
    }
}
