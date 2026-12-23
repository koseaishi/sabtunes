using System.Globalization;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// The group header an album falls under in the grid, which depends on how the grid is sorted.
/// </summary>
public static class AlbumGroups
{
    /// <summary>The group for names starting with a digit or a symbol.</summary>
    public const string NumbersAndSymbols = "#";

    /// <summary>The group for names in scripts without a simple index letter (kanji, for one).</summary>
    public const string Other = "Other";

    /// <summary>The group for albums without a year.</summary>
    public const string UnknownYear = "Unknown year";

    /// <summary>The group for albums added today.</summary>
    public const string Today = "Today";

    /// <summary>The group for albums added in the last seven days, before today.</summary>
    public const string ThisWeek = "This week";

    /// <summary>The group for albums added in the last thirty days, before this week.</summary>
    public const string ThisMonth = "This month";

    private const int DaysInWeek = 7;
    private const int DaysInMonth = 30;

    // The first hiragana of each row of the kana table (あかさたなはまやらわ), and where each row starts.
    private static readonly (char Start, string Row)[] KanaRows =
    [
        ('\u3041', "あ"), ('\u304B', "か"), ('\u3055', "さ"), ('\u305F', "た"), ('\u306A', "な"),
        ('\u306F', "は"), ('\u307E', "ま"), ('\u3083', "や"), ('\u3089', "ら"), ('\u308E', "わ"),
    ];

    private const char LastKana = '\u3093';

    /// <summary>Gets the group an album falls under.</summary>
    /// <param name="album">The album.</param>
    /// <param name="order">How the grid is sorted.</param>
    /// <param name="now">The current local time, for "added" groups.</param>
    /// <returns>The group's title.</returns>
    public static string Of(AlbumSummary album, AlbumSortOrder order, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(album);

        return order switch
        {
            AlbumSortOrder.Title => IndexOf(album.Title),
            AlbumSortOrder.YearNewest or AlbumSortOrder.YearOldest =>
                album.Year > 0 ? album.Year.ToString(CultureInfo.InvariantCulture) : UnknownYear,
            AlbumSortOrder.RecentlyAdded => AddedGroup(album.DateAddedTicks, now),
            _ => IndexOf(AlbumQuery.ArtistSortKey(album.AlbumArtist)),
        };
    }

    /// <summary>Gets the index entry a name is listed under: its first letter, or its kana row.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The index entry.</returns>
    public static string IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Folding makes "É" an "e", full-width "Ａ" an "a", and katakana hiragana with its voicing split off.
        var folded = AlbumQuery.Fold(name.Trim());
        if (folded.Length == 0)
        {
            return NumbersAndSymbols;
        }

        var first = folded[0];
        if (first is >= '\u3041' and <= LastKana)
        {
            return KanaRows.Last(row => first >= row.Start).Row;
        }

        if (!char.IsLetter(first))
        {
            return NumbersAndSymbols;
        }

        // Alphabets with case (Latin, Greek, Cyrillic) index by their capital; the rest share one group.
        var upper = char.ToUpperInvariant(first);
        return upper != first ? upper.ToString() : Other;
    }

    private static string AddedGroup(long addedUtcTicks, DateTime now)
    {
        if (addedUtcTicks <= 0)
        {
            return ThisMonth;
        }

        var added = new DateTime(addedUtcTicks, DateTimeKind.Utc).ToLocalTime();
        var days = (now.Date - added.Date).TotalDays;
        return days switch
        {
            <= 0 => Today,
            < DaysInWeek => ThisWeek,
            < DaysInMonth => ThisMonth,
            _ => added.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
        };
    }
}
