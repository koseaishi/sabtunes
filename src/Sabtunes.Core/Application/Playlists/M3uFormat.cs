using System.Globalization;
using System.Text;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Reads and writes .m3u / .m3u8 playlists, the format MusicBee, foobar2000 and most players share.
/// </summary>
public static class M3uFormat
{
    private const string Header = "#EXTM3U";
    private const string FileUrlPrefix = "file:///";

    /// <summary>Reads the file paths from a playlist.</summary>
    /// <param name="content">The playlist text.</param>
    /// <param name="baseDirectory">The playlist's folder, which relative paths start from.</param>
    /// <returns>The absolute file paths, in order.</returns>
    public static IReadOnlyList<string> Parse(string content, string baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(baseDirectory);

        var paths = new List<string>();
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith(FileUrlPrefix, StringComparison.OrdinalIgnoreCase))
            {
                line = Uri.UnescapeDataString(line[FileUrlPrefix.Length..]).Replace('/', Path.DirectorySeparatorChar);
            }
            else if (line.Contains("://", StringComparison.Ordinal))
            {
                // Streams and web links are not library files.
                continue;
            }

            paths.Add(Path.GetFullPath(Path.IsPathRooted(line) ? line : Path.Join(baseDirectory, line)));
        }

        return paths;
    }

    /// <summary>Writes a playlist with absolute paths, which every player understands.</summary>
    /// <param name="tracks">The songs, in order.</param>
    /// <returns>The playlist text (save it as UTF-8 with the .m3u8 extension).</returns>
    public static string Write(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var builder = new StringBuilder().Append(Header).Append("\r\n");
        foreach (var track in tracks)
        {
            var seconds = (long)Math.Round(track.Duration.TotalSeconds);
            var label = track.Artist.Length > 0 ? $"{track.Artist} - {track.Title}" : track.Title;
            builder.Append(CultureInfo.InvariantCulture, $"#EXTINF:{seconds},{label}\r\n");
            builder.Append(track.Path).Append("\r\n");
        }

        return builder.ToString();
    }
}
