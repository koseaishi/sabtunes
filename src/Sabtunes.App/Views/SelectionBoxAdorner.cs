using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// The box drawn while dragging out a selection: a dashed outline over a faint fill.
/// </summary>
internal sealed class SelectionBoxAdorner : Adorner
{
    // A static dash: 4 pixels on, 3 off. Frozen, so any UI thread may share it.
    private static readonly DashStyle Dash = CreateDash();

    private readonly Brush _fill;
    private readonly Pen _outline;
    private Rect _box = Rect.Empty;

    public SelectionBoxAdorner(UIElement adornedElement, Brush fill, Brush outline)
        : base(adornedElement)
    {
        _fill = fill;
        _outline = new Pen(outline, 1) { DashStyle = Dash };
        _outline.Freeze();
        IsHitTestVisible = false;
    }

    /// <summary>Gets or sets the box, in the adorned list's coordinates.</summary>
    public Rect Box
    {
        get => _box;
        set
        {
            if (_box != value)
            {
                _box = value;
                InvalidateVisual();
            }
        }
    }

    private static DashStyle CreateDash()
    {
        var dash = new DashStyle([4, 3], 0);
        dash.Freeze();
        return dash;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (_box.IsEmpty || _box.Width < 1 || _box.Height < 1)
        {
            return;
        }

        // Half-pixel offset keeps the 1 px dashes crisp.
        var crisp = new Rect(Math.Round(_box.X) + 0.5, Math.Round(_box.Y) + 0.5, Math.Round(_box.Width), Math.Round(_box.Height));
        drawingContext.DrawRectangle(_fill, _outline, crisp);
    }
}
