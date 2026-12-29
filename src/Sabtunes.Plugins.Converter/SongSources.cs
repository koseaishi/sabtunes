namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Turns what the user picked into songs to convert. Their folders are kept, so albums stay together.
/// </summary>
internal static class SongSources
{
    private static readonly HashSet<string> MusicExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".aac", ".ac3", ".aif", ".aifc", ".aiff", ".ape", ".dff", ".dsf", ".dts", ".flac", ".m4a", ".m4b", ".mka", ".mp2", ".mp3",
        ".mp4", ".mpc", ".oga", ".ogg", ".opus", ".tak", ".tta", ".wav", ".wma", ".wv",
    };

    // Hidden and system files are passed over by default.
    private static readonly EnumerationOptions Everywhere = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };

    /// <summary>Takes songs of the library, with the folders they have below the music folder.</summary>
    /// <param name="tracks">The songs.</param>
    /// <param name="musicFolders">The library's folders.</param>
    /// <returns>The songs to convert.</returns>
    public static IReadOnlyList<SongToConvert> FromTracks(IEnumerable<PluginTrack> tracks, IReadOnlyList<string> musicFolders) => tracks
        .Select(track => new SongToConvert(track.Path, NameBelow(FindRoot(track.Path, musicFolders), track.Path)))
        .ToList();

    /// <summary>Takes all music in a folder and the folders in it. Blocks while it reads them.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="destination">Where converted songs go. What is there already is left out if that is inside the folder.</param>
    /// <param name="cancellationToken">Stops looking.</param>
    /// <returns>The songs to convert.</returns>
    public static IReadOnlyList<SongToConvert> FromFolder(string folder, string destination, CancellationToken cancellationToken)
    {
        // The folder's own name comes along; a whole drive has none.
        var root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder)) ?? folder;
        var isDestinationInside = FolderPaths.IsInside(destination, folder);
        var songs = new List<SongToConvert>();
        foreach (var path in Directory.EnumerateFiles(folder, "*", Everywhere))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (MusicExtensions.Contains(Path.GetExtension(path)) && !(isDestinationInside && FolderPaths.IsInside(path, destination)))
            {
                songs.Add(new SongToConvert(path, NameBelow(root, path)));
            }
        }

        return songs.OrderBy(song => song.Path, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // A song from outside the music folders keeps only the folder it is in.
    private static string FindRoot(string path, IReadOnlyList<string> musicFolders) =>
        musicFolders.Where(folder => FolderPaths.IsInside(path, folder)).MaxBy(folder => folder.Length)
        ?? Path.GetDirectoryName(Path.GetDirectoryName(path))
        ?? Path.GetPathRoot(path)
        ?? "";

    private static string NameBelow(string root, string path) => Path.ChangeExtension(Path.GetRelativePath(root, path), null);
}
