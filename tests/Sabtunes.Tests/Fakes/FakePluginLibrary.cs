using Sabtunes.Plugins;

namespace Sabtunes.Tests.Fakes;

/// <summary>The library as a plugin sees it, with made-up songs.</summary>
internal sealed class FakePluginLibrary : IPluginLibrary
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public List<PluginTrack> Tracks { get; } = [];

    public List<(string Album, string ImagePath)> ChosenCovers { get; } = [];

    public IReadOnlyList<string> MusicFolders { get; init; } = [];

    public int ScanCount { get; private set; }

    public PluginTrack Add(string path, string album, string artist = "Artist")
    {
        var track = new PluginTrack
        {
            Path = path,
            Title = "Song",
            Artist = artist,
            AlbumArtist = artist,
            Album = album,
            DiscNumber = 1,
            TrackNumber = 1,
            Year = 2000,
            Duration = TimeSpan.FromMinutes(3),
        };
        Tracks.Add(track);
        return track;
    }

    public Task<IReadOnlyList<PluginTrack>> GetTracksAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PluginTrack>>(Tracks);

    public void RequestScan() => ScanCount++;

    public Task SetAlbumCoverAsync(IReadOnlyList<PluginTrack> tracks, string imagePath)
    {
        ChosenCovers.Add((tracks[0].Album, imagePath));
        return Task.CompletedTask;
    }
}
