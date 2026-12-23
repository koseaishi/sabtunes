using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class AlbumDetailsViewModelTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly InMemoryLibraryRepository _repository = new();
    private readonly PlaybackService _playback;
    private readonly AlbumDetailsViewModel _details;

    public AlbumDetailsViewModelTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _details = new AlbumDetailsViewModel(_playback, _repository, new RecordingShell());
    }

    public void Dispose()
    {
        _details.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task Show_WhileLoading_NeverPutsTheYearInTheArtist()
    {
        _repository.AlbumTracks[1] = TestTracks.Many("a.flac");
        var artists = new List<string>();
        _details.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AlbumDetailsViewModel.Artist))
            {
                artists.Add(_details.Artist);
            }
        };

        await _details.ShowCommand.ExecuteAsync(Tile(1, "Artist"));

        Assert.Equal(["Artist"], artists);
        Assert.StartsWith("2020", _details.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Show_OpensThePanelOnlyOnceItsContentIsReady()
    {
        _repository.AlbumTracks[1] = TestTracks.Many("a.flac");
        var summaryWhenOpened = "";
        _details.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AlbumDetailsViewModel.HasAlbum))
            {
                summaryWhenOpened = _details.Summary;
            }
        };

        await _details.ShowCommand.ExecuteAsync(Tile(1, "Artist"));

        Assert.True(_details.HasAlbum);
        Assert.NotEmpty(summaryWhenOpened);
    }

    [Fact]
    public async Task Show_AlbumWithoutTracks_ShowsTheTileArtistWithoutTheYear()
    {
        await _details.ShowCommand.ExecuteAsync(Tile(2, "Jim Perkins"));

        Assert.Equal("Jim Perkins", _details.Artist);
    }

    private static AlbumTileViewModel Tile(long id, string artist) =>
        new(new AlbumSummary(id, "key", artist, "Album", 2020, 1), "thumbnail.jpg");
}
