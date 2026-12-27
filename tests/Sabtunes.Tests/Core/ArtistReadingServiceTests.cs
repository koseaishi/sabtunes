using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class ArtistReadingServiceTests : IArtistReadingRepository, IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly FakeNameReader _reader = new();
    private readonly Dictionary<string, string> _saved = [];

    [Fact]
    public async Task ReadNewAsync_AsksOnlyForNamesStartingWithAKanji_Once()
    {
        _reader.Readings["雪国"] = "ゆきぐに";

        var hasNew = await ReadAsync(Album("雪国"), Album("雪国"), Album("Perfume"), Album("スピッツ"), Album("羊文学", "ひつじぶんがく"));

        Assert.True(hasNew);
        Assert.Equal(["雪国"], _reader.Asked);
        Assert.Equal("ゆきぐに", _saved["雪国"]);
    }

    [Fact]
    public async Task ReadNewAsync_NothingCanBeRead_SavesNothing()
    {
        Assert.False(await ReadAsync(Album("雪国")));
        Assert.Empty(_saved);
    }

    [Fact]
    public async Task ReadNewAsync_RareKanji_IsRead()
    {
        _reader.Readings["𠮷野"] = "よしの";

        Assert.True(await ReadAsync(Album("𠮷野")));
    }

    [Fact]
    public async Task ReadNewAsync_CancelledLater_KeepsWhatWasRead()
    {
        _reader.Asking = () =>
        {
            if (_reader.Asked.Count > 0)
            {
                _cancellation.Cancel();
            }
        };

        Assert.True(await ReadAsync(ManyAlbums()));
        Assert.InRange(_saved.Count, 1, ManyAlbums().Length - 1);
    }

    [Fact]
    public async Task ReadNewAsync_ReaderFails_KeepsWhatWasRead()
    {
        _reader.Asking = () =>
        {
            if (_reader.Asked.Count > 0)
            {
                throw new UnauthorizedAccessException();
            }
        };

        Assert.True(await ReadAsync(ManyAlbums()));
        Assert.InRange(_saved.Count, 1, ManyAlbums().Length - 1);
    }

    [Fact]
    public void Sort_WithReadings_ListsKanjiNamesBySound()
    {
        AlbumSummary[] albums = [Album("雪国", "ゆきぐに"), Album("スピッツ"), Album("竹内まりや", "たけうちまりや"), Album("あいみょん")];

        var sorted = AlbumQuery.Apply(albums, album => album, "", AlbumSortOrder.Artist);

        Assert.Equal(["あいみょん", "スピッツ", "竹内まりや", "雪国"], sorted.Select(album => album.AlbumArtist));
        Assert.Equal(["あ", "さ", "た", "や"], sorted.Select(album => AlbumGroups.Of(album, AlbumSortOrder.Artist)));
    }

    [Fact]
    public void Sort_TwoArtistsReadTheSame_KeepsEachOnesAlbumsTogether()
    {
        AlbumSummary[] albums = [Album("優", "ゆう", 2001), Album("悠", "ゆう", 2002), Album("優", "ゆう", 2003)];

        var sorted = AlbumQuery.Apply(albums, album => album, "", AlbumSortOrder.Artist);

        Assert.Equal(2, sorted.Zip(sorted.Skip(1)).Count(pair => pair.First.AlbumArtist == pair.Second.AlbumArtist) + 1);
    }

    public void Dispose() => _cancellation.Dispose();

    void IArtistReadingRepository.Save(IReadOnlyDictionary<string, string> readings)
    {
        foreach (var (name, reading) in readings)
        {
            _saved[name] = reading;
        }
    }

    private Task<bool> ReadAsync(params AlbumSummary[] albums) =>
        new ArtistReadingService(_reader, this, NullLogger<ArtistReadingService>.Instance).ReadNewAsync(albums, _cancellation.Token);

    private AlbumSummary[] ManyAlbums()
    {
        var names = Enumerable.Range(1, 50).Select(number => $"雪国{number}").ToList();
        names.ForEach(name => _reader.Readings[name] = "ゆきぐに");
        return names.Select(name => Album(name)).ToArray();
    }

    private static AlbumSummary Album(string artist, string? reading = null, int year = 2020) =>
        new(1, $"{artist}|{year}", artist, "Title", year, 10) { ArtistReading = reading };
}
