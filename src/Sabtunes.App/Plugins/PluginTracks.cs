using Sabtunes.Core.Domain;
using Sabtunes.Plugins;

namespace Sabtunes.App.Plugins;

/// <summary>
/// Turns the library's songs into what plugins see of them.
/// </summary>
internal static class PluginTracks
{
    public static PluginTrack From(Track track) => new()
    {
        Path = track.Path,
        Title = track.Title,
        Artist = track.Artist,
        AlbumArtist = track.AlbumArtist,
        Album = track.Album,
        DiscNumber = track.DiscNumber,
        TrackNumber = track.TrackNumber,
        Year = track.Year,
        Duration = track.Duration,
    };
}
