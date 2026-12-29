using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.Controls;

namespace Sabtunes.App.Views;

/// <summary>
/// Turns the playlists from a grid into a list and back: each cover grows or shrinks on its way to its new place, and
/// the name goes along. The playlist at the top stays there.
/// </summary>
/// <remarks>
/// The list makes new rows for its other look. They are laid out once, in their final places, and drawn where the old
/// ones were to begin with.
/// </remarks>
/// <param name="list">The playlists.</param>
/// <param name="nameElement">What the text block with a playlist's name is called.</param>
internal sealed class PlaylistMorph(ListBox list, string nameElement)
{
    private static readonly Duration MorphDuration = new(TimeSpan.FromMilliseconds(220));

    private readonly KeptRow _kept = new(list);

    // By playlist; empty without animations. Set from the moment the look changes until the new rows are laid out.
    private Dictionary<object, RowPlaces>? _before;

    /// <summary>Remembers where everything is drawn. To be called right before the look changes.</summary>
    public void Begin()
    {
        if (_before is not null || !list.IsVisible)
        {
            return;
        }

        _kept.Remember();
        _before = SystemParameters.ClientAreaAnimation
            ? FindRows().ToDictionary(row => row.DataContext, row => new RowPlaces(PlaceOf(FindCover(row)), PlaceOf(FindName(row))))
            : [];

        list.LayoutUpdated += OnLayoutUpdated;
    }

    // Before the first frame with the new rows is drawn.
    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        // Scrolling causes another layout, and with it another call.
        if (_kept.ScrollCloser())
        {
            return;
        }

        list.LayoutUpdated -= OnLayoutUpdated;
        if (_before is not { } before)
        {
            return;
        }

        _before = null;
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        foreach (var row in FindRows())
        {
            if (before.TryGetValue(row.DataContext, out var start))
            {
                Resize(FindCover(row), start.Cover);
                Move(FindName(row), start.Name);
            }
            else
            {
                // It was out of view.
                row.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, FillBehavior.Stop));
            }
        }
    }

    private IEnumerable<ListBoxItem> FindRows() => VisualTreeSearch.FindDescendants<ListBoxItem>(list);

    private static SquareBox? FindCover(ListBoxItem row) => VisualTreeSearch.FindDescendant<SquareBox>(row);

    private TextBlock? FindName(ListBoxItem row) =>
        VisualTreeSearch.FindDescendants<TextBlock>(row).FirstOrDefault(text => text.Name == nameElement);

    // Null while it is not shown, such as a name being typed.
    private Rect? PlaceOf(FrameworkElement? element) => element is { IsVisible: true, ActualWidth: > 0 }
        ? element.TransformToAncestor(list).TransformBounds(new Rect(element.RenderSize))
        : null;

    private void Resize(FrameworkElement? cover, Rect? start)
    {
        if (start is { } from && PlaceOf(cover) is { } to)
        {
            var scale = new ScaleTransform(from.Width / to.Width, from.Height / to.Height);
            // Not null: it has a place.
            cover!.RenderTransform = new TransformGroup { Children = { scale, Shift(from, to) } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(scale.ScaleX, 1));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(scale.ScaleY, 1));
        }
    }

    private void Move(FrameworkElement? name, Rect? start)
    {
        if (start is { } from && PlaceOf(name) is { } to)
        {
            // Not null: it has a place.
            name!.RenderTransform = Shift(from, to);
        }
    }

    private static TranslateTransform Shift(Rect from, Rect to)
    {
        // Set as well as animated: the animation only begins with the next frame.
        var shift = new TranslateTransform(from.X - to.X, from.Y - to.Y);
        shift.BeginAnimation(TranslateTransform.XProperty, Ease(shift.X, 0));
        shift.BeginAnimation(TranslateTransform.YProperty, Ease(shift.Y, 0));
        return shift;
    }

    private static DoubleAnimation Ease(double from, double to, FillBehavior fill = FillBehavior.HoldEnd) =>
        new(from, to, MorphDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = fill };

    private sealed record RowPlaces(Rect? Cover, Rect? Name);
}
