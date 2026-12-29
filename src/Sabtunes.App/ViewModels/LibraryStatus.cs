using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The wording of the library's status line.
/// </summary>
internal static class LibraryStatus
{
    public static string Loading => Phrase.Of("Loading library…");
    public static string LookingForChanges => Phrase.Of("Scanning library…");
    public static string ScanCancelled => Phrase.Of("Scan cancelled");
    public static string ReadingTags => Phrase.Of("Scanning: reading tags");
    public static string UpdatingArtwork => Phrase.Of("Scanning: updating artwork");
    public static string ReadingNames => Phrase.Of("Scanning: reading artist names…");

    private static string NoFolders => Phrase.Of("Add a music folder in Settings");

    /// <summary>Describes how many albums are shown.</summary>
    /// <param name="shown">The albums in the grid.</param>
    /// <param name="total">The albums in the library.</param>
    /// <param name="hasFolders">Whether there are music folders.</param>
    /// <returns>The status line.</returns>
    public static string DescribeAlbums(int shown, int total, bool hasFolders)
    {
        if (!hasFolders && total == 0)
        {
            return NoFolders;
        }

        return shown == total
            ? CountAlbums(total)
            : Phrase.With("{0:N0} of {1:N0} albums", shown, total);
    }

    /// <summary>Counts albums.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The number with the word for them.</returns>
    public static string CountAlbums(int count) =>
        Phrase.Count("{0:N0} album", "{0:N0} albums", count);

    /// <summary>Counts artists.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The number with the word for them.</returns>
    public static string CountArtists(int count) =>
        Phrase.Count("{0:N0} artist", "{0:N0} artists", count);

    /// <summary>Describes how far something is.</summary>
    /// <param name="activity">What is being done.</param>
    /// <param name="progress">How far it is.</param>
    /// <returns>The status line.</returns>
    public static string DescribeProgress(string activity, ScanProgress progress) =>
        Phrase.With("{0}… {1:N0} of {2:N0}", activity, progress.Processed, progress.Total);
}
