using Sabtunes.Core.Application.Library;
using TagLib;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Reads tags with TagLib#.
/// </summary>
internal sealed class TagLibTagReader : ITagReader
{
    private const string MultiValueSeparator = "; ";

    public TrackTags Read(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            var tag = file.Tag;

            return new TrackTags
            {
                Title = tag.Title ?? "",
                Artist = string.Join(MultiValueSeparator, tag.Performers),
                AlbumArtist = string.Join(MultiValueSeparator, tag.AlbumArtists),
                Album = tag.Album ?? "",
                DiscNumber = (int)tag.Disc,
                TrackNumber = (int)tag.Track,
                Year = (int)tag.Year,
                Genre = string.Join(MultiValueSeparator, tag.Genres),
                Duration = file.Properties?.Duration ?? TimeSpan.Zero,
                ReplayGainTrackDb = ToGain(tag.ReplayGainTrackGain),
                ReplayGainAlbumDb = ToGain(tag.ReplayGainAlbumGain),
            };
        }
        catch (Exception ex) when (IsUnreadableFile(ex))
        {
            throw new TagReadException(path, ex.Message, ex);
        }
    }

    internal static bool IsUnreadableFile(Exception ex) =>
        ex is CorruptFileException
            or UnsupportedFormatException
            or IOException
            or UnauthorizedAccessException;

    // TagLib# reports a missing ReplayGain tag as NaN.
    private static double? ToGain(double value) => double.IsNaN(value) ? null : value;
}
