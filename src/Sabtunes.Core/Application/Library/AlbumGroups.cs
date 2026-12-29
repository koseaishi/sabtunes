using System.Globalization;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// The group header an album falls under in the grid, which depends on how the grid is sorted.
/// </summary>
public static class AlbumGroups
{
    /// <summary>The group for names starting with a digit or a symbol.</summary>
    public const string NumbersAndSymbols = "#";

    /// <summary>The group for names in scripts without a simple index letter, and kanji names whose reading is not known.</summary>
    public static string Other => Phrase.Of("Other");

    /// <summary>The group for albums without a year.</summary>
    public static string UnknownYear => Phrase.Of("Unknown year");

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
    /// <returns>The group's title.</returns>
    public static string Of(AlbumSummary album, AlbumSortOrder order)
    {
        ArgumentNullException.ThrowIfNull(album);

        return order switch
        {
            AlbumSortOrder.YearNewest or AlbumSortOrder.YearOldest =>
                album.Year > 0 ? album.Year.ToString(CultureInfo.InvariantCulture) : UnknownYear,
            AlbumSortOrder.Format => AudioFormatNames.Of(album.Formats),
            _ => IndexOf(AlbumQuery.ArtistSortKey(album)),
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
}
