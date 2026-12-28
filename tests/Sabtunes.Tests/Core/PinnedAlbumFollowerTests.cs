using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

/// <summary>
/// Pins that stay with an album when its tags change.
/// </summary>
public sealed class PinnedAlbumFollowerTests
{
    private readonly InMemoryLibraryRepository _repository = new();
    private readonly UserSettingsService _settings = new(new InMemoryUserSettingsStore());
    private readonly PinnedAlbumFollower _follower;

    public PinnedAlbumFollowerTests() => _follower = new PinnedAlbumFollower(_repository, _settings);

    [Fact]
    public void Follow_AlbumRenamed_MovesThePinInPlace()
    {
        var playlist = new Pin(PinKind.Playlist, "1");
        var old = Library(("1", "Old"), ("2", "Old"), ("3", "Other"));
        Pin(PinOf(old[0]), playlist, PinOf(old[1]));
        _follower.Follow(old);

        var renamed = Library(("1", "New"), ("2", "New"), ("3", "Other"));
        _follower.Follow(renamed);

        Assert.Equal([PinOf(renamed[0]), playlist, PinOf(renamed[1])], _settings.Current.Pins);
    }

    [Fact]
    public void Follow_AlbumSplit_GoesWithMostOfItsSongs()
    {
        var old = Library(("1", "Old"), ("2", "Old"), ("3", "Old"));
        Pin(PinOf(old[0]));
        _follower.Follow(old);

        var split = Library(("1", "Few"), ("2", "Most"), ("3", "Most"));
        _follower.Follow(split);

        Assert.Equal([PinOf(split[1])], _settings.Current.Pins);
    }

    [Fact]
    public void Follow_OneSongMovedElsewhere_LeavesThePin()
    {
        var old = Library(("1", "Old"), ("2", "Old"));
        Pin(PinOf(old[0]));
        _follower.Follow(old);

        _follower.Follow(Library(("1", "New"), ("2", "Old")));

        Assert.Equal([PinOf(old[0])], _settings.Current.Pins);
    }

    [Fact]
    public void Follow_FilesGone_KeepsThePinForWhenTheyAreBack()
    {
        var old = Library(("1", "Old"));
        Pin(PinOf(old[0]));
        _follower.Follow(old);

        _follower.Follow(Library());

        Assert.Equal([PinOf(old[0])], _settings.Current.Pins);
    }

    [Fact]
    public void Follow_AskedBeforeTheAlbumsAreReadAgain_StillMovesThePin()
    {
        var old = Library(("1", "Old"));
        Pin(PinOf(old[0]));
        _follower.Follow(old);
        var renamed = Library(("1", "New"));

        // As the database has it in the middle of a scan: nothing is left under the old name.
        _repository.AlbumTracks.Clear();
        _follower.Follow(old);
        _follower.Follow(renamed);

        Assert.Equal([PinOf(renamed[0])], _settings.Current.Pins);
    }

    [Fact]
    public void Follow_RenamedToAnotherPinnedAlbum_LeavesOnePin()
    {
        var old = Library(("1", "Old"), ("2", "Other"));
        Pin(PinOf(old[0]), PinOf(old[1]));
        _follower.Follow(old);

        var merged = Library(("1", "Other"), ("2", "Other"));
        _follower.Follow(merged);

        Assert.Equal([PinOf(merged[0])], _settings.Current.Pins);
    }

    private void Pin(params Pin[] pins) => _settings.Update(settings => settings with { Pins = pins });

    private static Pin PinOf(AlbumSummary album) => new(PinKind.Album, album.Key);

    // Fills the library with songs, each a file name and its album, and gives the albums.
    private List<AlbumSummary> Library(params (string File, string Album)[] songs)
    {
        _repository.Tracks.Clear();
        _repository.AlbumTracks.Clear();
        var tracks = songs.Select(song => TestTracks.Create($@"C:\M\{song.File}.flac") with { Album = song.Album }).ToList();
        foreach (var track in tracks)
        {
            _repository.Tracks[track.Path] = track;
        }

        return tracks.GroupBy(track => track.AlbumKey).Select((album, index) =>
        {
            _repository.AlbumTracks[index] = album.ToList();
            return new AlbumSummary(index, album.Key, "Artist", album.First().Album, 2020, album.Count());
        }).ToList();
    }
}
