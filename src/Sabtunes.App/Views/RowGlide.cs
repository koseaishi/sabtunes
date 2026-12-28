using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Fills a list so that rows it already had glide to their new places and new ones fade in.
/// </summary>
/// <remarks>All rows of the list must be equally high.</remarks>
internal static class RowGlide
{
    /// <summary>Identifies the Items attached property. Bind it instead of <see cref="ItemsControl.ItemsSource"/>.</summary>
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.RegisterAttached(
        "Items", typeof(IReadOnlyList<IKeyedRow>), typeof(RowGlide), new PropertyMetadata(null, OnItemsChanged));

    private static readonly Duration GlideDuration = new(TimeSpan.FromMilliseconds(260));

    // Closer to its place than this a row is there already.
    private const double SamePlace = 0.5;

    public static IReadOnlyList<IKeyedRow>? GetItems(DependencyObject element) => (IReadOnlyList<IKeyedRow>?)element.GetValue(ItemsProperty);

    public static void SetItems(DependencyObject element, IReadOnlyList<IKeyedRow>? value) => element.SetValue(ItemsProperty, value);

    private static void OnItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list)
        {
            return;
        }

        var before = FindPlaces(list, e.OldValue as IReadOnlyList<IKeyedRow>);
        list.ItemsSource = e.NewValue as IReadOnlyList<IKeyedRow>;
        if (before is not null && SystemParameters.ClientAreaAnimation)
        {
            // Normal priority runs before the next frame is drawn, so nobody sees the rows in their new places first.
            list.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => Glide(list, before));
        }
    }

    // Where every row is, also those out of view; null when none is on screen.
    private static Dictionary<PlaylistRowKey, double>? FindPlaces(ListBox list, IReadOnlyList<IKeyedRow>? rows)
    {
        if (rows is null || !list.IsVisible || VisualTreeSearch.FindDescendant<ListBoxItem>(list) is not { ActualHeight: > 0 } shown)
        {
            return null;
        }

        var shownIndex = list.ItemContainerGenerator.IndexFromContainer(shown);
        if (shownIndex < 0)
        {
            return null;
        }

        var shownTop = PlaceOf(shown, list);
        var places = rows.Select((row, index) => (row.Key, Top: shownTop + ((index - shownIndex) * shown.ActualHeight)))
            .ToDictionary(place => place.Key, place => place.Top);

        // A row that is still gliding goes on from where it is seen.
        foreach (var gliding in VisualTreeSearch.FindDescendants<ListBoxItem>(list).Where(row => ShiftOf(row) != 0))
        {
            if (gliding.DataContext is IKeyedRow row)
            {
                places[row.Key] = PlaceOf(gliding, list) + ShiftOf(gliding);
            }
        }

        return places;
    }

    private static void Glide(ListBox list, Dictionary<PlaylistRowKey, double> before)
    {
        list.UpdateLayout();
        var rows = VisualTreeSearch.FindDescendants<ListBoxItem>(list).Where(row => row.DataContext is IKeyedRow).ToList();

        // Another playlist has no row in common with the one before. It just appears.
        if (!list.Items.OfType<IKeyedRow>().Any(row => before.ContainsKey(row.Key)))
        {
            return;
        }

        foreach (var row in rows)
        {
            if (!before.TryGetValue(((IKeyedRow)row.DataContext).Key, out var top))
            {
                row.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, GlideDuration, FillBehavior.Stop));
                continue;
            }

            // From far away a row only comes from the edge of the list, or it would race through.
            var distance = Math.Clamp(top, -row.ActualHeight, list.ActualHeight) - PlaceOf(row, list);
            if (Math.Abs(distance) > SamePlace)
            {
                var shift = new TranslateTransform();
                row.RenderTransform = shift;
                shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(distance, 0, GlideDuration, FillBehavior.Stop)
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                });
            }
        }
    }

    // Without the glide that may still be under way.
    private static double PlaceOf(ListBoxItem row, ListBox list) => row.TranslatePoint(default, list).Y - ShiftOf(row);

    private static double ShiftOf(ListBoxItem row) => row.RenderTransform is TranslateTransform shift ? shift.Y : 0;
}
