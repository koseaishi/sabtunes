using Sabtunes.Core.Domain;

namespace Sabtunes.Tests;

internal static class TestTracks
{
    public static Track Create(
        string path,
        double? trackGainDb = null,
        double? albumGainDb = null,
        int trackNumber = 1) => new()
        {
            Path = path,
            SizeBytes = 100,
            ModifiedUtc = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Title = Path.GetFileNameWithoutExtension(path),
            Artist = "Artist",
            AlbumArtist = "Artist",
            Album = "Album",
            DiscNumber = 1,
            TrackNumber = trackNumber,
            Year = 2020,
            Genre = "",
            Duration = TimeSpan.FromMinutes(3),
            ReplayGainTrackDb = trackGainDb,
            ReplayGainAlbumDb = albumGainDb,
        };

    public static IReadOnlyList<Track> Many(params string[] paths) => paths.Select(path => Create(path)).ToList();
}
