using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure.Files;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Gathers the image files around a track that could be its album's cover: its own folder, the album folder
/// above a disc folder, and the album's image folders (scans, artwork, covers, whatever they are called).
/// </summary>
internal static class FolderCoverSearch
{
    // Image folders are looked into this deep below the album folder (Scans\CD, Artwork\Booklet).
    private const int MaxSubfolderDepth = 2;

    // Stops a track lying loose in a huge folder from reading the whole tree.
    private const int MaxFoldersVisited = 40;

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    /// <summary>Finds the candidate images for a track's album.</summary>
    /// <param name="trackPath">A track of the album.</param>
    /// <param name="albumFolderName">Receives the album folder's name, often the release name.</param>
    /// <returns>The images found; empty when the folder cannot be read.</returns>
    public static IReadOnlyList<CoverCandidate> FindCandidates(string trackPath, out string? albumFolderName)
    {
        albumFolderName = null;
        var trackFolder = Path.GetDirectoryName(trackPath);
        if (trackFolder is null || !Directory.Exists(trackFolder))
        {
            return [];
        }

        var candidates = new List<CoverCandidate>();
        var albumFolder = trackFolder;
        var parent = Path.GetDirectoryName(trackFolder);
        if (parent is not null && CoverFinder.IsDiscFolder(Path.GetFileName(trackFolder)))
        {
            // The cover of a multi-disc album usually sits above the disc folders.
            albumFolder = parent;
            AddImages(trackFolder, CoverPlace.DiscFolder, candidates);
        }

        albumFolderName = Path.GetFileName(albumFolder);
        AddImages(albumFolder, CoverPlace.AlbumFolder, candidates);

        var visited = 0;
        AddSubfolderImages(albumFolder, trackFolder, depth: 1, candidates, ref visited);
        return candidates;
    }

    private static void AddSubfolderImages(string folder, string trackFolder, int depth, List<CoverCandidate> candidates, ref int visited)
    {
        foreach (var subfolder in SafeEnumerate(() => Directory.EnumerateDirectories(folder, "*", Options)))
        {
            if (++visited > MaxFoldersVisited)
            {
                return;
            }

            // Disc folders are read above; a folder with other music in it is another album, not artwork.
            if (string.Equals(subfolder, trackFolder, StringComparison.OrdinalIgnoreCase)
                || CoverFinder.IsDiscFolder(Path.GetFileName(subfolder))
                || HoldsAudio(subfolder))
            {
                continue;
            }

            AddImages(subfolder, CoverPlace.Subfolder, candidates);
            if (depth < MaxSubfolderDepth)
            {
                AddSubfolderImages(subfolder, trackFolder, depth + 1, candidates, ref visited);
            }
        }
    }

    private static void AddImages(string folder, CoverPlace place, List<CoverCandidate> candidates)
    {
        foreach (var file in SafeEnumerate(() => Directory.EnumerateFiles(folder, "*", Options)))
        {
            if (CoverFinder.ImageExtensions.Contains(Path.GetExtension(file)))
            {
                candidates.Add(new CoverCandidate(file, place));
            }
        }
    }

    private static bool HoldsAudio(string folder) =>
        SafeEnumerate(() => Directory.EnumerateFiles(folder, "*", Options)).Any(AudioFileSource.IsAudioFile);

    // A folder can vanish or lock between listing and reading; it then simply holds nothing.
    private static List<string> SafeEnumerate(Func<IEnumerable<string>> enumerate)
    {
        try
        {
            return enumerate().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
