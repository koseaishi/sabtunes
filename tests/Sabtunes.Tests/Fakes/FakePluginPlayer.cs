using Sabtunes.Plugins;

namespace Sabtunes.Tests.Fakes;

/// <summary>A player that does what a test says.</summary>
internal sealed class FakePluginPlayer : IPluginPlayer
{
    public event EventHandler? TrackChanged
    {
        add { }
        remove { }
    }

    public event EventHandler? StateChanged
    {
        add { }
        remove { }
    }

    public PluginTrack? CurrentTrack { get; set; }

    public bool IsPlaying { get; set; }

    public TimeSpan Position { get; set; }

    /// <summary>Makes a song of 3 minutes current.</summary>
    /// <param name="title">Its title.</param>
    public void SetTrack(string title) => CurrentTrack = new PluginTrack
    {
        Path = @"C:\Music\1.flac",
        Title = title,
        Artist = "Artist",
        AlbumArtist = "Album artist",
        Album = "Album",
        DiscNumber = 1,
        TrackNumber = 1,
        Year = 2005,
        Duration = TimeSpan.FromMinutes(3),
    };
}
