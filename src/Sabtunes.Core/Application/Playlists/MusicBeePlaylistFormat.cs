using System.Diagnostics.CodeAnalysis;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Reads MusicBee's own playlist files (.mbp).
/// </summary>
/// <remarks>
/// The format is not documented. In files of versions 2 and 3 of the player it is, as <see cref="BinaryReader"/> reads it: a
/// number for the version, a text with the library's folder, how the list is shown, how many songs there are, and for each
/// its path and a number.
/// </remarks>
public static class MusicBeePlaylistFormat
{
    /// <summary>The extension of the files.</summary>
    public const string Extension = ".mbp";

    // A 16-bit and three 32-bit numbers.
    private const int LookSize = 14;

    /// <summary>Reads the paths of the songs, in their order.</summary>
    /// <param name="content">The file.</param>
    /// <param name="paths">The paths; those that are not files on this computer are left out.</param>
    /// <returns><see langword="false"/> if the file is laid out differently.</returns>
    public static bool TryParse(byte[] content, [NotNullWhen(true)] out IReadOnlyList<string>? paths)
    {
        ArgumentNullException.ThrowIfNull(content);

        paths = null;
        using var reader = new BinaryReader(new MemoryStream(content));
        try
        {
            reader.ReadInt32();
            reader.ReadString();
            if (reader.ReadBytes(LookSize).Length < LookSize)
            {
                return false;
            }

            var count = reader.ReadInt32();
            var found = new List<string>();
            for (var i = 0; i < count; i++)
            {
                found.Add(reader.ReadString());
                reader.ReadInt32();
            }

            // Anything left over means that the numbers before were something else.
            if (count < 0 || reader.BaseStream.Position != content.Length)
            {
                return false;
            }

            paths = found.Where(Path.IsPathFullyQualified).ToList();
            return true;
        }
        catch (Exception ex) when (ex is EndOfStreamException or FormatException or IOException)
        {
            return false;
        }
    }
}
