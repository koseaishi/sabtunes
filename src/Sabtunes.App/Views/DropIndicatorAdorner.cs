using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Shows where dropped items go: a line between rows, or an outline around the row they go into.
/// </summary>
internal sealed class DropIndicatorAdorner : Adorner
{
    private const double Thickness = 2;
    private const double Inset = 4;
    private const double OutlineCorner = 4;

    private readonly Pen _pen;
    private double _lineY;
    private Rect? _box;

    public DropIndicatorAdorner(UIElement adornedElement, Brush brush)
        : base(adornedElement)
    {
        _pen = new Pen(brush, Thickness);
        _pen.Freeze();
        IsHitTestVisible = false;
    }

    /// <summary>Shows a line at this height in the adorned list.</summary>
    /// <param name="y">The height.</param>
    public void ShowLine(double y)
    {
        if (_box is not null || _lineY != y)
        {
            _box = null;
            _lineY = y;
            InvalidateVisual();
        }
    }

    /// <summary>Outlines a row of the adorned list.</summary>
    /// <param name="bounds">The row's bounds in the list.</param>
    public void ShowBox(Rect bounds)
    {
        if (_box != bounds)
        {
            _box = bounds;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (_box is { } box)
        {
            box.Inflate(-Thickness / 2, -Thickness / 2);
            drawingContext.DrawRoundedRectangle(null, _pen, box, OutlineCorner, OutlineCorner);
            return;
        }

        var width = AdornedElement.RenderSize.Width;
        drawingContext.DrawLine(_pen, new Point(Inset, _lineY), new Point(width - Inset, _lineY));
    }
}
