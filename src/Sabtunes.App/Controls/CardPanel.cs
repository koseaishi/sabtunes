using System.Windows;
using System.Windows.Controls;

namespace Sabtunes.App.Controls;

/// <summary>
/// Lays out cards in columns of equal width that fill the panel: as many as fit at <see cref="MinColumnWidth"/>.
/// </summary>
public sealed class CardPanel : Panel
{
    /// <summary>Identifies the <see cref="MinColumnWidth"/> property.</summary>
    public static readonly DependencyProperty MinColumnWidthProperty = DependencyProperty.Register(
        nameof(MinColumnWidth),
        typeof(double),
        typeof(CardPanel),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Gets or sets how narrow a column may get before there is one less.</summary>
    public double MinColumnWidth
    {
        get => (double)GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth : availableSize.Width;
        var columns = CountColumns(width);
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(width / columns, double.PositiveInfinity));
        }

        return new Size(width, Rows(columns).Sum(RowHeight));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = CountColumns(finalSize.Width);
        var columnWidth = finalSize.Width / columns;
        var top = 0.0;
        foreach (var row in Rows(columns))
        {
            var height = RowHeight(row);
            for (var i = 0; i < row.Length; i++)
            {
                row[i].Arrange(new Rect(i * columnWidth, top, columnWidth, height));
            }

            top += height;
        }

        return finalSize;
    }

    private int CountColumns(double width) => Math.Max(1, (int)(width / MinColumnWidth));

    private IEnumerable<UIElement[]> Rows(int columns) => InternalChildren.Cast<UIElement>().Chunk(columns);

    private static double RowHeight(UIElement[] row) => row.Max(child => child.DesiredSize.Height);
}
