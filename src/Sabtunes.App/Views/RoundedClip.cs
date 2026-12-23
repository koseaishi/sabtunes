using System.Windows;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// Clips an element to a rounded rectangle, so covers get round corners without an opacity mask.
/// </summary>
public static class RoundedClip
{
    /// <summary>Identifies the CornerRadius attached property.</summary>
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius",
        typeof(CornerRadius),
        typeof(RoundedClip),
        new PropertyMetadata(default(CornerRadius), OnCornerRadiusChanged));

    /// <summary>Gets the clip radius (its top-left value is used for every corner).</summary>
    /// <param name="element">The element.</param>
    /// <returns>The radius.</returns>
    public static CornerRadius GetCornerRadius(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (CornerRadius)element.GetValue(CornerRadiusProperty);
    }

    /// <summary>Sets the clip radius (its top-left value is used for every corner).</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">The radius.</param>
    public static void SetCornerRadius(DependencyObject element, CornerRadius value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(CornerRadiusProperty, value);
    }

    private static void OnCornerRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.SizeChanged -= OnSizeChanged;
        element.SizeChanged += OnSizeChanged;
        UpdateClip(element);
    }

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateClip((FrameworkElement)sender);

    private static void UpdateClip(FrameworkElement element)
    {
        var radius = GetCornerRadius(element).TopLeft;
        if (radius <= 0)
        {
            element.Clip = null;
            return;
        }

        var clip = new RectangleGeometry(new Rect(element.RenderSize), radius, radius);
        clip.Freeze();
        element.Clip = clip;
    }
}
