using System.Globalization;
using System.Text;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// How the album grid is ordered.
/// </summary>
public enum AlbumSortOrder
{
    /// <summary>By album artist (ignoring a leading "The"), then year, then title.</summary>
    Artist,

    /// <summary>The same from the last artist to the first; each artist's albums stay in order.</summary>
    ArtistDescending,

    /// <summary>Newest release first; albums without a year last.</summary>
    YearNewest,

    /// <summary>Oldest release first; albums without a year last.</summary>
    YearOldest,
}

/// <summary>
/// Filters and sorts albums for the grid. Pure, so it can run off the UI thread.
/// </summary>
public static class AlbumQuery
{
    private const string ArticlePrefix = "The ";

    // Katakana that have a hiragana twin, and the distance between the two blocks.
    private const char FirstFoldableKatakana = '\u30A1';
    private const char LastFoldableKatakana = '\u30F6';
    private const int KatakanaToHiragana = 0x60;

    // Japanese voicing marks stay: they tell か from が.
    private const char CombiningVoicedMark = '\u3099';
    private const char CombiningSemiVoicedMark = '\u309A';

    /// <summary>Keeps the items whose album matches every search word, in the requested order.</summary>
    /// <typeparam name="T">The item type, e.g. a tile view model.</typeparam>
    /// <param name="items">The items.</param>
    /// <param name="album">Gets an item's album.</param>
    /// <param name="search">Words to find in the album, its artist or its tracks; blank keeps everything.</param>
    /// <param name="order">The order.</param>
    /// <param name="index">What albums can be found by; without one, only title and album artist count.</param>
    /// <returns>The matching items, sorted.</returns>
    public static IReadOnlyList<T> Apply<T>(
        IEnumerable<T> items,
        Func<T, AlbumSummary> album,
        string? search,
        AlbumSortOrder order,
        AlbumSearchIndex? index = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(album);

        var searchIndex = index ?? AlbumSearchIndex.Empty;
        var terms = SplitTerms(search).Select(Fold).ToArray();
        var matches = terms.Length == 0 ? items : items.Where(item => searchIndex.Matches(album(item), terms));
        return Sort(matches, album, order).ToList();
    }

    /// <summary>
    /// Folds text for searching: case, accents, full/half width and hiragana/katakana stop mattering,
    /// the same way on every machine whatever its culture settings.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The folded text, to compare ordinally.</returns>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Compatibility decomposition turns half-width kana and full-width letters into the usual forms,
        // and splits accented letters into letter + accent.
        var decomposed = text.Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark
                && character is not (CombiningVoicedMark or CombiningSemiVoicedMark))
            {
                continue;
            }

            var folded = character is >= FirstFoldableKatakana and <= LastFoldableKatakana
                ? (char)(character - KatakanaToHiragana)
                : character;
            builder.Append(char.ToLowerInvariant(folded));
        }

        return builder.ToString();
    }

    /// <summary>Splits search text into words.</summary>
    /// <param name="search">The search text.</param>
    /// <returns>The words; empty when the text is blank.</returns>
    public static string[] SplitTerms(string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? []
            : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<T> Sort<T>(IEnumerable<T> items, Func<T, AlbumSummary> album, AlbumSortOrder order)
    {
        var text = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType);
        return order switch
        {
            AlbumSortOrder.ArtistDescending => items
                .OrderByDescending(item => ArtistSortKey(album(item)), text)
                .ThenBy(item => album(item).AlbumArtist, text)
                .ThenBy(item => album(item).Year)
                .ThenBy(item => album(item).Title, text),
            AlbumSortOrder.YearNewest => items
                .OrderBy(item => album(item).Year == 0)
                .ThenByDescending(item => album(item).Year)
                .ThenBy(item => ArtistSortKey(album(item)), text)
                .ThenBy(item => album(item).Title, text),
            AlbumSortOrder.YearOldest => items
                .OrderBy(item => album(item).Year == 0)
                .ThenBy(item => album(item).Year)
                .ThenBy(item => ArtistSortKey(album(item)), text)
                .ThenBy(item => album(item).Title, text),
            _ => items
                .OrderBy(item => ArtistSortKey(album(item)), text)
                .ThenBy(item => album(item).AlbumArtist, text)
                .ThenBy(item => album(item).Year)
                .ThenBy(item => album(item).Title, text),
        };
    }

    // Kanji names sort by their reading, and "The Beatles" under B, as in most players.
    internal static string ArtistSortKey(AlbumSummary album) => album.ArtistReading ?? WithoutArticle(album.AlbumArtist);

    private static string WithoutArticle(string artist) =>
        artist.StartsWith(ArticlePrefix, StringComparison.OrdinalIgnoreCase) && artist.Length > ArticlePrefix.Length
            ? artist[ArticlePrefix.Length..]
            : artist;
}
