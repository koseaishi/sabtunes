using System.Globalization;
using Sabtunes.Core.Domain;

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

    /// <summary>Formats a total length: "48 min", or "3 h 12 min" past an hour.</summary>
    public static string FormatLong(TimeSpan time)
    {
        var minutes = (long)Math.Round(Math.Max(0, time.TotalMinutes));
        return minutes >= 60
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60} min")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes} min");
    }

    public static string FormatSeconds(double seconds) =>
        Format(TimeSpan.FromSeconds(double.IsFinite(seconds) ? seconds : 0));

    /// <summary>Describes how many songs there are and how long they play.</summary>
    /// <param name="tracks">The songs.</param>
    /// <returns>For example "20 songs · 1 h 31 min".</returns>
    public static string DescribeSongs(IReadOnlyCollection<Track> tracks)
    {
        var length = TimeSpan.FromTicks(tracks.Sum(track => track.Duration.Ticks));
        return string.Create(CultureInfo.CurrentCulture, $"{tracks.Count} {(tracks.Count == 1 ? "song" : "songs")} · {FormatLong(length)}");
    }
}
