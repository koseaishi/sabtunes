using System.Globalization;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Formats track times the way players show them: 3:07, or 1:02:45 past an hour.
/// </summary>
internal static class TimeFormat
{
    public static string Format(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            time = TimeSpan.Zero;
        }

        var format = time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss";
        return time.ToString(format, CultureInfo.InvariantCulture);
    }

    public static string FormatSeconds(double seconds) =>
        Format(TimeSpan.FromSeconds(double.IsFinite(seconds) ? seconds : 0));
}
