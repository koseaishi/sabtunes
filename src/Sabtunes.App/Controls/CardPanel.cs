using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// Lays out cards of a fixed size in rows, as many next to each other as fit. Spare width is shared out between them
/// unless there is too much of it. The cards glide when that or the number in a row changes.
/// </summary>
public sealed class CardPanel : Panel
{
    private static readonly Duration GlideDuration = new(TimeSpan.FromMilliseconds(200));

    // Where the last layout put the cards, and how.
    private readonly Dictionary<UIElement, Point> _places = [];
    private (int Columns, bool IsSpread)? _arrangement;

    // How far the cards were scrolled before the layout that is under way. Fewer rows can leave less to scroll.
    private double? _scrolledBefore;

    private double ScrolledBy => VisualTreeSearch.FindAncestor<ScrollContentPresenter>(this)?.VerticalOffset ?? 0;

    protected override Size MeasureOverride(Size availableSize)
    {
        // Measured more than once when the scroll bar comes or goes.
        _scrolledBefore ??= ScrolledBy;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        var width = double.IsInfinity(availableSize.Width) ? CardWidth : availableSize.Width;
        return new Size(width, Rows(CountColumns(width)).Sum(RowHeight));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = CountColumns(finalSize.Width);
        var cardWidth = CardWidth;
        var gap = TileGaps.Find(finalSize.Width, cardWidth);
        var glides = _arrangement is { } last && last != (columns, gap > 0) && IsVisible && SystemParameters.ClientAreaAnimation;
        _arrangement = (columns, gap > 0);

        var scrolled = new Vector(0, _scrolledBefore is { } offset ? ScrolledBy - offset : 0);
        _scrolledBefore = null;
        var before = new Dictionary<UIElement, Point>(_places);
        _places.Clear();
        var top = 0.0;
        foreach (var row in Rows(columns))
        {
            var height = RowHeight(row);
            for (var i = 0; i < row.Length; i++)
            {
                // On whole pixels, or the covers would look blurred.
                var place = new Point(Math.Floor(gap + (i * (cardWidth + gap))), top);
                row[i].Arrange(new Rect(place, new Size(cardWidth, height)));
                _places[row[i]] = place;
                if (glides && before.TryGetValue(row[i], out var start))
                {
                    Glide(row[i], start - place + scrolled);
                }
            }

            top += height;
        }

        return finalSize;
    }

    private double CardWidth => InternalChildren.Cast<UIElement>().Select(child => child.DesiredSize.Width).DefaultIfEmpty().Max();

    private int CountColumns(double width) => CardWidth > 0 ? Math.Max(1, (int)(width / CardWidth)) : 1;

    private IEnumerable<UIElement[]> Rows(int columns) => InternalChildren.Cast<UIElement>().Chunk(columns);

    private static double RowHeight(UIElement[] row) => row.Max(child => child.DesiredSize.Height);

    // A card still on its way goes on from where it is drawn.
    private static void Glide(UIElement card, Vector offset)
    {
        if (card.RenderTransform is not TranslateTransform { IsFrozen: false } shift)
        {
            shift = new TranslateTransform();
            card.RenderTransform = shift;
        }

        Animate(shift, TranslateTransform.XProperty, shift.X + offset.X);
        Animate(shift, TranslateTransform.YProperty, shift.Y + offset.Y);
    }

    private static void Animate(TranslateTransform shift, DependencyProperty property, double start)
    {
        // The animation only begins with the next frame; until then the card would be at its new place.
        shift.BeginAnimation(property, null);
        shift.SetValue(property, start);
        shift.BeginAnimation(
            property,
            new DoubleAnimation(start, 0, GlideDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
