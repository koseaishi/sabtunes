namespace Sabtunes.Plugins.Converter;

/// <summary>
/// How folders lie in each other.
/// </summary>
internal static class FolderPaths
{
    /// <summary>Gets whether a file or folder is somewhere below a folder.</summary>
    /// <param name="path">The file or folder.</param>
    /// <param name="folder">The folder; it is not inside itself.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public static bool IsInside(string path, string folder)
    {
        // A drive such as E:\ keeps its separator.
        var start = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        return path.Length > start.Length && path.StartsWith(start, StringComparison.OrdinalIgnoreCase);
    }
}
