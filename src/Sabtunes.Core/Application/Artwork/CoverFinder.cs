using System.Text.RegularExpressions;

namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Picks an album's cover from the image files around its tracks, for albums whose files carry no cover.
/// </summary>
/// <remarks>
/// Names are ranked, best first: <c>cover</c>, <c>front</c> or <c>folder</c> on their own; names that contain
/// one of those; names that match the album or its folder (covers are often named after the release); any other
/// image. Backs, inlays, trays and the like are never picked, and disc or booklet scans only as a last resort.
/// </remarks>
public static partial class CoverFinder
{
    /// <summary>The image file extensions looked at, all lower case.</summary>
    public static readonly IReadOnlySet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".bmp", ".gif", ".tif", ".tiff",
    };

    private const int ExactNameScore = 100;
    private const int FrontScore = 90;
    private const int CoverScore = 85;
    private const int FolderScore = 80;
    private const int AlbumArtScore = 75;
    private const int ReleaseNameScore = 70;
    private const int PlainImageScore = 30;
    private const int SideImageScore = 10;

    // The shortest album or folder name matched against image names; shorter ones match too much by chance.
    private const int MinimumReleaseNameLength = 3;

    // Never the front of the album.
    private static readonly HashSet<string> OtherSideWords = new(StringComparer.Ordinal)
    {
        "back", "backcover", "rear", "inlay", "inside", "inner", "tray", "spine", "matrix", "sticker",
    };

    // Pictures of the release that are not its cover; only used when nothing better exists.
    private static readonly HashSet<string> SideImageWords = new(StringComparer.Ordinal)
    {
        "cd", "cd1", "cd2", "disc", "disk", "booklet", "obi", "poster", "label", "artist", "band", "page", "insert",
    };

    /// <summary>
    /// Ranks the images that could be the album's cover, best first.
    /// </summary>
    /// <param name="candidates">The images around the album.</param>
    /// <param name="albumTitle">The album title from the tags, if known.</param>
    /// <param name="albumFolderName">The name of the album's folder, often the release name.</param>
    /// <returns>The paths worth trying in order; empty when no image could be the cover.</returns>
    public static IReadOnlyList<string> Rank(IEnumerable<CoverCandidate> candidates, string? albumTitle, string? albumFolderName)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var title = Simplify(albumTitle);
        var folder = Simplify(albumFolderName);
        return candidates
            .Select(candidate => (candidate, score: Score(Path.GetFileNameWithoutExtension(candidate.Path), title, folder)))
            .Where(ranked => ranked.score > 0)
            .OrderByDescending(ranked => ranked.score)
            .ThenBy(ranked => ranked.candidate.Place)
            .ThenBy(ranked => Path.GetFileName(ranked.candidate.Path), StringComparer.OrdinalIgnoreCase)
            .Select(ranked => ranked.candidate.Path)
            .ToList();
    }

    /// <summary>
    /// Tells whether a folder is one disc of a multi-disc album, such as <c>CD1</c>, <c>Disc 2</c> or
    /// <c>Disk 1 - Live</c>, so its images and its parent's belong to the same album.
    /// </summary>
    /// <param name="folderName">The folder's name.</param>
    /// <returns><see langword="true"/> for disc folders.</returns>
    public static bool IsDiscFolder(string folderName) => DiscFolderPattern().IsMatch(folderName);

    /// <summary>Scores an image name; zero or less means never the cover.</summary>
    /// <param name="name">The file name without extension.</param>
    /// <param name="title">The simplified album title.</param>
    /// <param name="folder">The simplified album folder name.</param>
    /// <returns>The score.</returns>
    internal static int Score(string name, string title, string folder)
    {
        var words = WordPattern().Matches(name.ToLowerInvariant()).Select(match => match.Value).ToList();
        if (words.Count == 0 || words.Exists(OtherSideWords.Contains))
        {
            return 0;
        }

        var joined = string.Concat(words);
        return joined switch
        {
            "cover" or "front" or "folder" or "frontcover" or "albumart" => ExactNameScore,
            _ when words.Contains("front") => FrontScore,
            _ when joined.Contains("cover", StringComparison.Ordinal) => CoverScore,
            _ when joined.Contains("folder", StringComparison.Ordinal) => FolderScore,
            _ when joined.StartsWith("albumart", StringComparison.Ordinal) => AlbumArtScore,
            _ when words.Exists(SideImageWords.Contains) => SideImageScore,
            _ when MatchesRelease(joined, title, folder) => ReleaseNameScore,
            _ => PlainImageScore,
        };
    }

    // "Analord 08.png" in "AFX - Analord 08 (2005) [FLAC]", or the album title inside the image name.
    private static bool MatchesRelease(string name, string title, string folder) =>
        (title.Length >= MinimumReleaseNameLength && name.Contains(title, StringComparison.Ordinal))
        || (name.Length >= MinimumReleaseNameLength && !name.All(char.IsAsciiDigit) && folder.Contains(name, StringComparison.Ordinal));

    // Lower case letters and digits only, so punctuation and spacing differences do not matter.
    private static string Simplify(string? text) =>
        text is null ? "" : string.Concat(WordPattern().Matches(text.ToLowerInvariant()).Select(match => match.Value));

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"^\s*(cd|dis[ck])\s*[-_.]?\s*\d+\b", RegexOptions.IgnoreCase)]
    private static partial Regex DiscFolderPattern();
}
