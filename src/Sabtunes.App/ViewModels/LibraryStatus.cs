using System.Globalization;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The wording of the library's status line.
/// </summary>
internal static class LibraryStatus
{
    public const string Loading = "Loading library…";
    public const string LookingForChanges = "Scanning library…";
    public const string ScanCancelled = "Scan cancelled";
    public const string ReadingTags = "Scanning: reading tags";
    public const string UpdatingArtwork = "Scanning: updating artwork";
    public const string ReadingNames = "Scanning: reading artist names…";

    private const string NoFolders = "Add a music folder in Settings";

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
            : string.Create(CultureInfo.CurrentCulture, $"{shown:N0} of {total:N0} albums");
    }

    /// <summary>Counts albums.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The number with the word for them.</returns>
    public static string CountAlbums(int count) =>
        string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? "album" : "albums")}");

    /// <summary>Counts artists.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The number with the word for them.</returns>
    public static string CountArtists(int count) =>
        string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? "artist" : "artists")}");

    /// <summary>Describes how far something is.</summary>
    /// <param name="activity">What is being done.</param>
    /// <param name="progress">How far it is.</param>
    /// <returns>The status line.</returns>
    public static string DescribeProgress(string activity, ScanProgress progress) =>
        string.Create(CultureInfo.CurrentCulture, $"{activity}… {progress.Processed:N0} of {progress.Total:N0}");
}
