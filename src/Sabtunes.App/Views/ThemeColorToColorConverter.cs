using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Sabtunes.App.Theming;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Views;

/// <summary>
/// Converts between Core's <see cref="ThemeColor"/> and WPF's <see cref="Color"/>, both ways, for the colour picker.
/// </summary>
public sealed class ThemeColorToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ThemeColor color ? ThemeResources.ToColor(color) : Colors.Transparent;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Color color ? new ThemeColor(color.A, color.R, color.G, color.B) : Binding.DoNothing;
}
