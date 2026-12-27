using System.Windows;
using WpfToolkit.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// The album grid's rows of tiles. Evenly spaced tiles are kept together on the left while the gaps would be too large.
/// </summary>
public sealed class TilePanel : VirtualizingWrapPanel
{
    /// <summary>Identifies the <see cref="Spacing"/> property.</summary>
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing),
        typeof(SpacingMode),
        typeof(TilePanel),
        new FrameworkPropertyMetadata(SpacingMode.Uniform, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Gets or sets where the width left over in a row goes, as long as it is not too much.</summary>
    public SpacingMode Spacing
    {
        get => (SpacingMode)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var isTooWide = Spacing == SpacingMode.Uniform && TileGaps.Find(availableSize.Width, ItemSize.Width) == 0;
        SpacingMode = isTooWide ? SpacingMode.None : Spacing;
        return base.MeasureOverride(availableSize);
    }
}
