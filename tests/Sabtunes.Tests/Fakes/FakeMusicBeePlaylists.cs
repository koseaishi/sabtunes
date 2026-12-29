using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Tests.Fakes;

/// <summary>Playlists that pretend to be MusicBee's.</summary>
internal sealed class FakeMusicBeePlaylists : IMusicBeePlaylists
{
    public List<ForeignPlaylist> Playlists { get; } = [];

    public int UnreadableCount { get; set; }

    public ForeignPlaylists Find() => new(Playlists.ToList(), UnreadableCount);
}
