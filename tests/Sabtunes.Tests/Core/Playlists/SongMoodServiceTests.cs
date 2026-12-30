using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class SongMoodServiceTests
{
    private readonly InMemoryLibraryRepository _library = new();
    private readonly InMemorySongSounds _sounds = new();

    [Fact]
    public async Task Find_LoudAndDriving_IsEnergetic_AndQuietMinor_IsMelancholic()
    {
        // From quiet, dull and minor to loud, bright and major.
        var tracks = Enumerable.Range(0, 20).Select(number => TestTracks.Create($@"C:\M\{number:00}.flac") with { Genre = "" }).ToList();
        _library.UpsertTracks(tracks);
        _sounds.Save(tracks.Select((track, number) => Measured(track, new SongSound(number - 40, number, number, number))).ToList());

        Assert.Equal(SongMood.Energetic, await FindAsync(tracks[^1]));
        Assert.Equal(SongMood.Melancholic, await FindAsync(tracks[1]));
    }

    [Fact]
    public async Task Find_NothingKnown_IsAny() =>
        Assert.Equal(SongMood.Any, await FindAsync(TestTracks.Create(@"C:\M\a.flac") with { Genre = "" }));

    private static MeasuredSong Measured(Track track, SongSound sound) => new(new SongFile(track.Path, new FileStamp(1, DateTime.UnixEpoch)), sound, null);

    private async Task<SongMood> FindAsync(Track track)
    {
        using var tags = InMemorySongTagEdits.CreateService();
        return await new SongMoodService(_library, _sounds, tags, TimeProvider.System).FindAsync(track, CancellationToken.None);
    }
}
