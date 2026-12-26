using Sabtunes.Core.Application.Tags;
using TagLib;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Artists as they are written in the file. ID3v2.3, the usual kind in MP3 files, separates several artists with a
/// slash, so TagLib# takes "AC/DC" for two; nothing in the file tells the cases apart, and the text is kept whole.
/// </summary>
internal static class ArtistTags
{
    private const byte FirstVersionWithRealSeparators = 4;
    private const string SplitAt = "/";

    /// <summary>Reads the song's artists.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The artists in one line.</returns>
    public static string ReadPerformers(TagLib.File file) => Read(file, tag => tag.Performers);

    /// <summary>Reads the album's artists.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The artists in one line.</returns>
    public static string ReadAlbumArtists(TagLib.File file) => Read(file, tag => tag.AlbumArtists);

    /// <summary>Splits a line into the values to store.</summary>
    /// <param name="file">The file they are for.</param>
    /// <param name="value">The artists in one line.</param>
    /// <returns>The values; a single one with its semicolons where a slash would have to separate them.</returns>
    public static string[] Split(TagLib.File file, string value) =>
        FindSlashSeparated(file) is null || value.Length == 0 ? TagText.Split(value) : [value];

    private static string Read(TagLib.File file, Func<Tag, string[]> select)
    {
        if (FindSlashSeparated(file) is { } tag && select(tag) is { Length: > 0 } parts)
        {
            return string.Join(SplitAt, parts);
        }

        return TagText.Join(select(file.Tag));
    }

    private static TagLib.Id3v2.Tag? FindSlashSeparated(TagLib.File file) =>
        file.GetTag(TagTypes.Id3v2, create: false) is TagLib.Id3v2.Tag { Version: < FirstVersionWithRealSeparators } tag ? tag : null;
}
