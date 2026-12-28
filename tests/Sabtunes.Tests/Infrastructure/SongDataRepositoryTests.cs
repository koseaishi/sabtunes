using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Data;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// What is stored about songs besides their tags: ratings and sounds.
/// </summary>
public sealed class SongDataRepositoryTests : IDisposable
{
    private const string Song = @"C:\M\a.flac";

    private readonly TemporaryDirectory _directory = new();
    private readonly LibraryRepository _library;
    private readonly SongRatingRepository _ratings;
    private readonly SongSoundRepository _sounds;

    public SongDataRepositoryTests()
    {
        var factory = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        _library = new LibraryRepository(factory);
        _library.Initialize();
        _library.UpsertTracks(TestTracks.Many(Song, @"C:\M\b.flac"));
        _ratings = new SongRatingRepository(factory);
        _sounds = new SongSoundRepository(factory);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Ratings_AreReplacedAndRemoved()
    {
        var liked = new SongRating(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), 3);
        _ratings.Save(new Dictionary<string, SongRating> { [Song] = new(null, 5), ["other"] = new(null, 1) });
        _ratings.Save(new Dictionary<string, SongRating> { [Song.ToUpperInvariant()] = liked, ["other"] = SongRating.None });

        var stored = Assert.Single(_ratings.GetRatings());

        Assert.Equal(liked, stored.Value);
        Assert.Equal(DateTimeKind.Utc, stored.Value.LikedUtc?.Kind);
    }

    [Fact]
    public void Ratings_StayWhenTheSongLeavesTheLibrary()
    {
        _ratings.Save(new Dictionary<string, SongRating> { [Song] = new(null, 5) });

        _library.RemoveTracks([Song]);

        Assert.Equal(5, _ratings.GetRatings()[Song].Stars);
    }

    [Fact]
    public void Sounds_ChangedFileIsMeasuredAgain()
    {
        var sound = new SongSound(-8.5, 10.25, 1.5, -0.125);
        var files = _sounds.GetUnmeasured();
        Assert.Equal(2, files.Count);

        _sounds.Save(files.Select(file => new MeasuredSong(file, file.Path == Song ? sound : null)).ToList());

        Assert.Empty(_sounds.GetUnmeasured());
        Assert.Equal(sound, Assert.Single(_sounds.GetSounds()).Value);

        _library.UpsertTracks([TestTracks.Create(Song) with { SizeBytes = 101 }]);
        Assert.Equal(Song, Assert.Single(_sounds.GetUnmeasured()).Path);
    }

    [Fact]
    public void TagScores_AreKept_AndSongsWithoutThemAreAskedForAgain()
    {
        var files = _sounds.GetUnmeasured();
        _sounds.Save(files.Select(file => new MeasuredSong(file, null)).ToList());
        Assert.Equal(2, _sounds.GetUntagged().Count);

        _sounds.Save(files.Select(file => new MeasuredSong(file, null, file.Path == Song ? [0.5f, 0.125f] : [])).ToList());

        Assert.Empty(_sounds.GetUntagged());
        var (path, scores) = Assert.Single(_sounds.GetTagScores());
        Assert.Equal(Song, path);
        Assert.Equal([(Half)0.5, (Half)0.125], scores);
    }
}
