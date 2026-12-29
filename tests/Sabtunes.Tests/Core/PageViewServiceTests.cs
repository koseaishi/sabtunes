using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class PageViewServiceTests
{
    private readonly InMemoryUserSettingsStore _store = new();
    private readonly PageViewService _views;

    public PageViewServiceTests()
    {
        _views = new PageViewService(new UserSettingsService(_store));
    }

    [Fact]
    public async Task Change_WithoutAnOwnView_CountsForAllPagesOfItsKind()
    {
        await _views.ChangeAsync(PageKeys.ListenLater, view => view with { Order = AlbumSortOrder.YearNewest });

        Assert.Equal(AlbumSortOrder.YearNewest, _views.Get(PageKeys.Albums).Order);
        Assert.Equal(AlbumSortOrder.YearNewest, _views.Get(PageKeys.AlbumsOf("Beta")).Order);
        Assert.Null(_views.Get(PageKeys.Playlist(1)).Order);

        await _views.ChangeAsync(PageKeys.Playlist(1), view => view with { Order = AlbumSortOrder.Artist });

        Assert.Equal(AlbumSortOrder.Artist, _views.Get(PageKeys.Playlist(2)).Order);
        Assert.Equal(AlbumSortOrder.YearNewest, _views.Get(PageKeys.Albums).Order);
    }

    [Fact]
    public async Task OwnView_StartsAsThePageLooks_AndIsLeftAloneUntilShared()
    {
        var beta = PageKeys.AlbumsOf("Beta");
        await _views.ChangeAsync(beta, view => view with { ShowsGroups = false });

        await _views.ToggleOwnAsync(beta);
        Assert.True(_views.HasOwn(PageKeys.AlbumsOf("BETA")));
        Assert.False(_views.Get(beta).ShowsGroups);

        await _views.ChangeAsync(beta, view => view with { Order = AlbumSortOrder.YearOldest });
        await _views.ChangeAsync(PageKeys.Albums, view => view with { ShowsGroups = true });
        Assert.Equal((AlbumSortOrder.YearOldest, false), (_views.Get(beta).Order, _views.Get(beta).ShowsGroups));
        Assert.Equal(AlbumSortOrder.Artist, _views.Get(PageKeys.Albums).Order);

        await _views.ToggleOwnAsync(beta);
        Assert.Equal(_views.Get(PageKeys.Albums), _views.Get(beta));
        Assert.Empty(_store.Stored.OwnPageViews);
    }

    [Fact]
    public void OrderFromBeforeThereWereViews_IsKept()
    {
        _store.Stored = new UserSettings { AlbumSort = "YearNewest" };

        Assert.Equal(AlbumSortOrder.YearNewest, _views.Get(PageKeys.Albums).Order);
        Assert.Null(_views.Get(PageKeys.Playlist(1)).Order);
    }

    [Theory]
    [InlineData(true, true, 19, false)]
    [InlineData(true, true, 20, true)]
    [InlineData(true, false, 1, true)]
    [InlineData(false, false, 100, false)]
    public void Groups_NeedEnoughAlbums_UnlessTheUserWantsThemAnyway(bool shows, bool skipsFew, int count, bool expected) =>
        Assert.Equal(expected, new PageView { ShowsGroups = shows, SkipsFewGroups = skipsFew }.HasGroups(count));
}
