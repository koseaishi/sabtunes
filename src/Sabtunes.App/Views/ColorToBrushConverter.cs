using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Sabtunes.App.Theming;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Views;

/// <summary>
/// Turns a <see cref="ThemeColor"/> (or a WPF <see cref="Color"/>) into a frozen brush. Binding a brush's Color inside a template or popup
/// fails until the brush joins the tree; a converted brush has nothing to resolve.
/// </summary>
public sealed class ColorToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ThemeColor themeColor)
        {
            return ThemeResources.ToBrush(themeColor);
        }

        if (value is not Color color)
        {
            return Brushes.Transparent;
        }

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
