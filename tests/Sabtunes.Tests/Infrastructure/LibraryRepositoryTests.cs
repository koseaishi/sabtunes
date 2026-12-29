using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Data;

namespace Sabtunes.Tests.Infrastructure;

public sealed class LibraryRepositoryTests : IDisposable
{
    private static readonly DateTime Now = new(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly TemporaryDirectory _directory = new();
    private readonly LibraryRepository _repository;

    public LibraryRepositoryTests()
    {
        _repository = new LibraryRepository(new SqliteConnectionFactory(new StoragePaths(_directory.Path)));
        _repository.Initialize();
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Initialize_CalledTwice_KeepsData()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac")]);

        _repository.Initialize();

        Assert.Single(_repository.GetFileStamps());
    }

    [Fact]
    public void UpsertTracks_SamePathDifferentCase_UpdatesExistingRow()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac", size: 1)]);
        _repository.UpsertTracks([CreateTrack(@"c:\m\01.FLAC", size: 2)]);

        var stamps = _repository.GetFileStamps();

        Assert.Single(stamps);
        Assert.Equal(2, stamps[@"C:\M\01.flac"].SizeBytes);
    }

    [Fact]
    public void GetFileStamps_RoundTripsModifiedTimeExactly()
    {
        var modified = new DateTime(2023, 3, 4, 5, 6, 7, DateTimeKind.Utc).AddTicks(1234567);
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac", modifiedUtc: modified)]);

        var stamp = _repository.GetFileStamps()[@"C:\M\01.flac"];

        Assert.Equal(modified, stamp.ModifiedUtc);
        Assert.Equal(DateTimeKind.Utc, stamp.ModifiedUtc.Kind);
    }

    [Fact]
    public void GetTracksByPath_KeepsTheRequestedOrderAndSkipsMissingFiles()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac"), CreateTrack(@"C:\M\02.flac"), CreateTrack(@"C:\M\03.flac")]);

        var tracks = _repository.GetTracksByPath([@"C:\M\03.flac", @"C:\M\gone.flac", @"c:\m\01.FLAC", @"C:\M\03.flac"]);

        Assert.Equal([@"C:\M\03.flac", @"C:\M\01.flac", @"C:\M\03.flac"], tracks.Select(track => track.Path));
    }

    [Fact]
    public void GetAlbums_ComesWithTheArtistsReading()
    {
        var readings = new ArtistReadingRepository(new SqliteConnectionFactory(new StoragePaths(_directory.Path)));
        const string Artist = "雪国";
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac") with { Artist = Artist, AlbumArtist = Artist }]);
        _repository.RebuildAlbums(Now);
        Assert.Null(_repository.GetAlbums()[0].ArtistReading);

        readings.Save(new Dictionary<string, string> { [Artist] = "あ" });
        readings.Save(new Dictionary<string, string> { [Artist] = "い" });

        Assert.Equal("い", _repository.GetAlbums()[0].ArtistReading);
        var track = Assert.Single(_repository.GetAllTracks());
        Assert.Equal(track, Assert.Single(_repository.GetTracksByPath([track.Path])));
        Assert.Equal(track, Assert.Single(_repository.GetAlbumTracks(_repository.GetAlbums()[0].Id)));
        Assert.Equal("い", track.ArtistReading);
    }

    [Fact]
    public void GetAlbumTrackText_ListsTrackTitlesAndArtistsPerAlbum()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\01.flac"), CreateTrack(@"C:\M\02.flac")]);
        _repository.RebuildAlbums(Now);
        var album = Assert.Single(_repository.GetAlbums());
        var tracks = _repository.GetAlbumTracks(album.Id);

        var text = _repository.GetAlbumTrackText()[album.Id];

        Assert.All(tracks, track =>
        {
            Assert.Contains(track.Title, text, StringComparison.Ordinal);
            Assert.Contains(track.Artist, text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void GetAlbumIdsWithSongsBy_FindsTheAlbumsOnce_WhateverTheCase()
    {
        _repository.UpsertTracks(
        [
            CreateTrack(@"C:\M\01.flac") with { Artist = "Guest" },
            CreateTrack(@"C:\M\02.flac") with { Artist = "Guest" },
            CreateTrack(@"C:\M\03.flac"),
        ]);
        _repository.RebuildAlbums(Now);
        var album = Assert.Single(_repository.GetAlbums());

        Assert.Equal([album.Id], _repository.GetAlbumIdsWithSongsBy("guest"));
        Assert.Empty(_repository.GetAlbumIdsWithSongsBy("Gues"));
    }

    [Fact]
    public void GetTracksByPath_Empty_ReturnsEmpty() => Assert.Empty(_repository.GetTracksByPath([]));

    [Fact]
    public void RebuildAlbums_GroupsTracksByAlbumKey()
    {
        _repository.UpsertTracks(
        [
            CreateTrack(@"C:\M\A\01.flac", album: "Kid A", trackNumber: 1),
            CreateTrack(@"C:\M\A\02.flac", album: "KID A ", trackNumber: 2),
            CreateTrack(@"C:\M\B\01.flac", album: "Amnesiac", trackNumber: 1),
        ]);

        _repository.RebuildAlbums(Now);
        var albums = _repository.GetAlbums();

        Assert.Equal(2, albums.Count);
        Assert.Equal(2, albums.Single(album => album.Title.StartsWith("Kid", StringComparison.OrdinalIgnoreCase)).TrackCount);
    }

    [Fact]
    public void RebuildAlbums_UsesFirstDiscAndTrackAsCoverTrack()
    {
        _repository.UpsertTracks(
        [
            CreateTrack(@"C:\M\A\d2-01.flac", discNumber: 2, trackNumber: 1),
            CreateTrack(@"C:\M\A\d1-05.flac", discNumber: 1, trackNumber: 5),
            CreateTrack(@"C:\M\A\d1-02.flac", discNumber: 1, trackNumber: 2),
        ]);

        _repository.RebuildAlbums(Now);

        Assert.Equal(@"C:\M\A\d1-02.flac", _repository.GetAlbumsNeedingArtwork().Single().CoverTrackPath);
    }

    [Fact]
    public void GetAlbumTracks_ReturnsTracksInDiscAndTrackOrder()
    {
        _repository.UpsertTracks(
        [
            CreateTrack(@"C:\M\A\d2-01.flac", discNumber: 2, trackNumber: 1),
            CreateTrack(@"C:\M\A\d1-02.flac", discNumber: 1, trackNumber: 2),
            CreateTrack(@"C:\M\A\d1-01.flac", discNumber: 1, trackNumber: 1),
            CreateTrack(@"C:\M\B\01.flac", album: "Other"),
        ]);
        _repository.RebuildAlbums(Now);
        var album = _repository.GetAlbums().Single(summary => summary.Title == "Album");

        var tracks = _repository.GetAlbumTracks(album.Id);

        Assert.Equal(
            [@"C:\M\A\d1-01.flac", @"C:\M\A\d1-02.flac", @"C:\M\A\d2-01.flac"],
            tracks.Select(track => track.Path));
        Assert.Equal(TimeSpan.FromMinutes(3), tracks[0].Duration);
    }

    [Fact]
    public void RebuildAlbums_KeepsAlbumIdWhenTracksChange()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac")]);
        _repository.RebuildAlbums(Now);
        var originalId = _repository.GetAlbums().Single().Id;

        _repository.UpsertTracks([CreateTrack(@"C:\M\A\02.flac", trackNumber: 2)]);
        _repository.RebuildAlbums(Now.AddDays(1));

        Assert.Equal(originalId, _repository.GetAlbums().Single().Id);
    }

    [Fact]
    public void RebuildAlbums_AlbumRenamed_KeepsItsDateAdded()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac", album: "Kid B")]);
        _repository.RebuildAlbums(Now);

        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac", album: "Kid A"), CreateTrack(@"C:\M\B\01.flac", album: "New")]);
        _repository.RebuildAlbums(Now.AddDays(1));

        var dates = _repository.GetAlbums().ToDictionary(album => album.Title, album => album.DateAddedTicks);
        Assert.Equal(new Dictionary<string, long> { ["Kid A"] = Now.Ticks, ["New"] = Now.AddDays(1).Ticks }, dates);
    }

    [Fact]
    public void RebuildAlbums_AfterAllTracksRemoved_DeletesAlbum()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac")]);
        _repository.RebuildAlbums(Now);

        _repository.RemoveTracks([@"C:\M\A\01.flac"]);
        _repository.RebuildAlbums(Now);

        Assert.Empty(_repository.GetAlbums());
    }

    [Fact]
    public void MarkArtworkChecked_AlbumNoLongerNeedsArtworkUntilTracksChange()
    {
        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac")]);
        _repository.RebuildAlbums(Now);

        _repository.MarkArtworkChecked(_repository.GetAlbumsNeedingArtwork());
        Assert.Empty(_repository.GetAlbumsNeedingArtwork());

        _repository.UpsertTracks([CreateTrack(@"C:\M\A\01.flac", modifiedUtc: Now.AddHours(1))]);
        _repository.RebuildAlbums(Now);
        Assert.Single(_repository.GetAlbumsNeedingArtwork());
    }

    [Fact]
    public void Formats_AreKeptForTracks_AndPutTogetherForAlbums()
    {
        _repository.UpsertTracks(
        [
            CreateTrack(@"C:\M\01.flac") with { Format = AudioFormats.Flac16 },
            CreateTrack(@"C:\M\02.flac", trackNumber: 2) with { Format = AudioFormats.Flac16 },
            CreateTrack(@"C:\M\03.mp3", trackNumber: 3) with { Format = AudioFormats.Mp3 },
        ]);
        _repository.RebuildAlbums(Now);

        var album = Assert.Single(_repository.GetAlbums());
        Assert.Equal(AudioFormats.Flac16 | AudioFormats.Mp3, album.Formats);
        AudioFormats[] expected = [AudioFormats.Flac16, AudioFormats.Flac16, AudioFormats.Mp3];
        Assert.Equal(expected, _repository.GetAlbumTracks(album.Id).Select(track => track.Format));
        Assert.Equal(expected, _repository.GetAllTracks().OrderBy(track => track.TrackNumber).Select(track => track.Format));
        Assert.Equal(AudioFormats.Mp3, Assert.Single(_repository.GetTracksByPath([@"C:\M\03.mp3"])).Format);
    }

    [Fact]
    public void GetFileStamps_TrackFromBeforeFormatsWereKept_MatchesNoFile_UntilItIsReadAgain()
    {
        var track = CreateTrack(@"C:\M\01.flac");
        _repository.UpsertTracks([track]);
        using (var connection = new SqliteConnectionFactory(new StoragePaths(_directory.Path)).Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE tracks SET format = NULL;";
            command.ExecuteNonQuery();
        }

        Assert.NotEqual(track.SizeBytes, _repository.GetFileStamps()[track.Path].SizeBytes);
        Assert.Equal(track, Assert.Single(_repository.GetAllTracks()));

        // Also when its format turns out to be unknown: it must not be read by every scan.
        _repository.UpsertTracks([track]);
        Assert.Equal(new FileStamp(track.SizeBytes, track.ModifiedUtc), _repository.GetFileStamps()[track.Path]);
    }

    private static Track CreateTrack(
        string path,
        string album = "Album",
        int discNumber = 1,
        int trackNumber = 1,
        long size = 100,
        DateTime? modifiedUtc = null) => new()
        {
            Path = path,
            SizeBytes = size,
            ModifiedUtc = modifiedUtc ?? Now,
            Title = Path.GetFileNameWithoutExtension(path),
            Artist = "Artist",
            AlbumArtist = "Artist",
            Album = album,
            DiscNumber = discNumber,
            TrackNumber = trackNumber,
            Year = 2001,
            Genre = "",
            Duration = TimeSpan.FromMinutes(3),
        };
}
