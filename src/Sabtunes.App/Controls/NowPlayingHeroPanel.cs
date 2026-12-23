using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// Lays out a square cover above its caption so both always fit the viewport: the cover takes the height the
/// caption leaves, up to the panel's full width.
/// </summary>
/// <remarks>
/// The first child is the cover, the second the caption. The panel is at least as tall as the viewport, so
/// whatever follows it is only seen by scrolling. <see cref="FullHeight"/> and <see cref="CompactHeight"/> let
/// the surrounding layout stop at the heights where the cover is largest and smallest.
/// </remarks>
public sealed class NowPlayingHeroPanel : Panel
{
    // The smallest cover that is still recognizable.
    private const double MinimumCoverSize = 96;

    /// <summary>Identifies the <see cref="ViewportHeight"/> property.</summary>
    public static readonly DependencyProperty ViewportHeightProperty = DependencyProperty.Register(
        nameof(ViewportHeight),
        typeof(double),
        typeof(NowPlayingHeroPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private static readonly DependencyPropertyKey FullHeightPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(FullHeight),
        typeof(double),
        typeof(NowPlayingHeroPanel),
        new PropertyMetadata(double.PositiveInfinity));

    private static readonly DependencyPropertyKey CompactHeightPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(CompactHeight),
        typeof(double),
        typeof(NowPlayingHeroPanel),
        new PropertyMetadata(MinimumCoverSize));

    /// <summary>Identifies the <see cref="FullHeight"/> property.</summary>
    public static readonly DependencyProperty FullHeightProperty = FullHeightPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="CompactHeight"/> property.</summary>
    public static readonly DependencyProperty CompactHeightProperty = CompactHeightPropertyKey.DependencyProperty;

    /// <summary>
    /// The width beside the cover once its height limits it, so widening the panel no longer makes it larger.
    /// Zero while the cover spans the full width.
    /// </summary>
    public double SpareWidth { get; private set; }

    /// <summary>The visible height of the scroll viewer around the panel.</summary>
    public double ViewportHeight
    {
        get => (double)GetValue(ViewportHeightProperty);
        set => SetValue(ViewportHeightProperty, value);
    }

    /// <summary>The height, margins included, at which the cover spans the full width.</summary>
    public double FullHeight => (double)GetValue(FullHeightProperty);

    /// <summary>The height, margins included, at which the cover is at its smallest.</summary>
    public double CompactHeight => (double)GetValue(CompactHeightProperty);

    private double VerticalMargin => Margin.Top + Margin.Bottom;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2)
        {
            throw new InvalidOperationException($"{nameof(NowPlayingHeroPanel)} needs exactly a cover and a caption.");
        }

        var width = availableSize.Width;
        var caption = InternalChildren[1];
        caption.Measure(new Size(width, double.PositiveInfinity));

        var captionHeight = caption.DesiredSize.Height;
        var height = Math.Max(ViewportHeight - VerticalMargin, SmallestCover(width) + captionHeight);
        var coverSize = CoverSize(width, height, captionHeight);
        InternalChildren[0].Measure(new Size(coverSize, coverSize));
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = finalSize.Width;
        var captionHeight = InternalChildren[1].DesiredSize.Height;
        var coverSize = CoverSize(width, finalSize.Height, captionHeight);
        InternalChildren[0].Arrange(new Rect((width - coverSize) / 2, 0, coverSize, coverSize));
        InternalChildren[1].Arrange(new Rect(0, coverSize, width, captionHeight));
        SpareWidth = Math.Max(0, width - coverSize);

        // Published here, not while measuring: WPF drops a parent's re-measure request while that parent is
        // itself measuring, so the row bound to these heights would keep its old size.
        SetValue(FullHeightPropertyKey, width + captionHeight + VerticalMargin);
        SetValue(CompactHeightPropertyKey, SmallestCover(width) + captionHeight + VerticalMargin);
        return finalSize;
    }

    private static double SmallestCover(double width) => Math.Min(width, MinimumCoverSize);

    private static double CoverSize(double width, double height, double captionHeight) =>
        Math.Clamp(height - captionHeight, 0, width);
}
