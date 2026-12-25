using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// Lays out the album panel's header: a square cover with the text beside it, or below it at full width when the
/// panel is too narrow for both.
/// </summary>
/// <remarks>The children are the cover, the text and the close button, which stays in the top right corner.</remarks>
public sealed class AlbumHeaderPanel : Panel
{
    // Narrower than this, ordinary titles and names break in the middle of words.
    private const double MinimumTextWidth = 170;

    private const double Gap = 12;

    /// <summary>Identifies the <see cref="CoverSize"/> property.</summary>
    public static readonly DependencyProperty CoverSizeProperty = DependencyProperty.Register(
        nameof(CoverSize),
        typeof(double),
        typeof(AlbumHeaderPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Gets or sets the width and height of the cover, as far as it fits beside the button.</summary>
    public double CoverSize
    {
        get => (double)GetValue(CoverSizeProperty);
        set => SetValue(CoverSizeProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 3)
        {
            throw new InvalidOperationException($"{nameof(AlbumHeaderPanel)} needs exactly a cover, a text and a button.");
        }

        InternalChildren[2].Measure(availableSize);
        var (cover, text) = Place(availableSize.Width);
        InternalChildren[0].Measure(cover.Size);
        InternalChildren[1].Measure(new Size(text.Width, double.PositiveInfinity));

        // Whole pixels: text seldom ends on one, and the icons below would look blurred.
        var height = Math.Ceiling(Math.Max(cover.Height, text.Y + InternalChildren[1].DesiredSize.Height));
        return new Size(availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (cover, text) = Place(finalSize.Width);
        var button = InternalChildren[2].DesiredSize;
        var textHeight = InternalChildren[1].DesiredSize.Height;

        // Beside the cover the text stands on the cover's bottom edge.
        var isBeside = text.Y == 0;
        var top = isBeside ? Math.Max(0, cover.Height - textHeight) : text.Y;
        InternalChildren[0].Arrange(cover);
        InternalChildren[1].Arrange(new Rect(text.X, top, text.Width, textHeight));
        InternalChildren[2].Arrange(new Rect(new Point(Math.Max(0, finalSize.Width - button.Width), 0), button));
        return finalSize;
    }

    // The text's height is not known yet, and left at zero.
    private (Rect Cover, Rect Text) Place(double width)
    {
        var beforeButton = Math.Max(0, width - InternalChildren[2].DesiredSize.Width);
        var coverSize = Math.Min(CoverSize, beforeButton);
        var cover = new Rect(0, 0, coverSize, coverSize);
        var besideWidth = beforeButton - coverSize - Gap;
        return besideWidth >= MinimumTextWidth
            ? (cover, new Rect(coverSize + Gap, 0, besideWidth, 0))
            : (cover, new Rect(0, coverSize + Gap, width, 0));
    }
}
