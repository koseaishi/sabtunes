using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class LikeServiceTests : IDisposable
{
    private readonly ManualTimeProvider _time = new();
    private readonly InMemorySongRatings _store = new();
    private readonly SongRatingService _ratings;
    private readonly PlaylistService _playlists;
    private readonly LikeService _likes;

    public LikeServiceTests()
    {
        var playlists = new InMemoryPlaylistRepository();
        _ratings = new SongRatingService(_store, _time);
        _playlists = new PlaylistService(playlists, playlists, new InMemoryLibraryRepository(), _ratings, new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), _time);
        _likes = new LikeService(_ratings, _playlists);
    }

    public void Dispose()
    {
        _playlists.Dispose();
        _ratings.Dispose();
    }

    [Fact]
    public async Task Toggle_TwoFirstLikesAtOnce_MakeOnePlaylist()
    {
        await Task.WhenAll(_likes.ToggleAsync(["a"]), _likes.ToggleAsync(["b"]));

        Assert.True(Assert.Single(_playlists.Playlists).Rule?.IsLikedOnly);
        Assert.True(_ratings.Get("a").IsLiked && _ratings.Get("b").IsLiked);
    }

    [Fact]
    public async Task Toggle_PlaylistWasDeleted_StaysAway()
    {
        await _likes.ToggleAsync(["a"]);
        await _playlists.DeleteAsync(_playlists.Playlists[0]);

        await _likes.ToggleAsync(["b"]);

        Assert.Empty(_playlists.Playlists);
    }

    [Fact]
    public async Task Toggle_TwiceAtOnce_UndoesItself()
    {
        await Task.WhenAll(_likes.ToggleAsync(["a"]), _likes.ToggleAsync(["a"]));

        Assert.False(_ratings.Get("a").IsLiked);
    }

    [Fact]
    public async Task Toggle_SomeAreLikedAlready_LikesTheRestAndKeepsTheirTime()
    {
        await _likes.ToggleAsync(["a"]);
        await _ratings.RateAsync(["a"], 4);
        var before = _ratings.Get("a");
        _time.Advance(TimeSpan.FromDays(1));

        await _likes.ToggleAsync(["a", "b"]);

        Assert.Equal(before, _ratings.Get("a"));
        Assert.True(_ratings.Get("b").LikedUtc > before.LikedUtc);
        Assert.Equal(before, _store.GetRatings()["a"]);
    }

    [Fact]
    public async Task Rating_ChangesOnlyThePlaylistsThatDependOnIt()
    {
        await _playlists.CreateAsync("Newest", new AutoPlaylistRule());
        var rated = await _playlists.CreateAsync("Rated", new AutoPlaylistRule { LeastStars = 4 });
        await _playlists.CreateAsync("Mix", new AutoPlaylistRule { LeastStars = 4, Order = AutoPlaylistOrder.Mix });
        var changed = new List<long>();
        _playlists.ContentsChanged += (_, e) => changed.Add(e.PlaylistId);

        await _ratings.RateAsync(["a"], 5);

        Assert.Equal([rated.Id], changed);
    }
}
