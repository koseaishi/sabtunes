using System.Globalization;

namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// How tags are written as text in the editor: numbers as digits, several artists or genres in one line.
/// </summary>
public static class TagText
{
    private const char ValueSeparator = ';';
    private const string JoinedSeparator = "; ";
    private const int HighestYear = 9999;

    // The most every tag format can hold (MP4 stores 16 bits).
    private const int HighestNumber = 65535;

    /// <summary>Tidies what was typed into a field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="text">What was typed.</param>
    /// <param name="value">The value to store; empty clears the tag.</param>
    /// <returns><see langword="false"/> when the text is not valid for the field.</returns>
    public static bool TryNormalize(TagField field, string text, out string value)
    {
        ArgumentNullException.ThrowIfNull(text);

        value = text.Trim();
        if (value.Length == 0)
        {
            return true;
        }

        if (HoldsSeveralValues(field))
        {
            value = Join(Split(value));
            return true;
        }

        if (!IsNumber(field))
        {
            return true;
        }

        var highest = field == TagField.Year ? HighestYear : HighestNumber;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number > highest)
        {
            return false;
        }

        value = FromNumber((uint)number);
        return true;
    }

    /// <summary>Tells whether a field holds a number.</summary>
    /// <param name="field">The field.</param>
    /// <returns><see langword="true"/> for the year, track and disc.</returns>
    public static bool IsNumber(TagField field) => field is TagField.Year or TagField.TrackNumber or TagField.DiscNumber;

    /// <summary>Splits a line into its artists or genres.</summary>
    /// <param name="text">The values with semicolons between them.</param>
    /// <returns>The values.</returns>
    public static string[] Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Split(ValueSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Puts several artists or genres in one line.</summary>
    /// <param name="values">The values.</param>
    /// <returns>The line.</returns>
    public static string Join(IEnumerable<string> values) => string.Join(JoinedSeparator, values);

    /// <summary>Writes a number tag as text.</summary>
    /// <param name="number">The number; 0 means the tag is missing.</param>
    /// <returns>The digits, or empty for 0.</returns>
    public static string FromNumber(uint number) => number == 0 ? "" : number.ToString(CultureInfo.InvariantCulture);

    /// <summary>Reads a number tag back from its text.</summary>
    /// <param name="value">A value from <see cref="TryNormalize"/>.</param>
    /// <returns>The number, or 0 when empty.</returns>
    public static uint ToNumber(string value) =>
        uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static bool HoldsSeveralValues(TagField field) => field is TagField.Artist or TagField.AlbumArtist or TagField.Genre;
}
