using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class AlbumGroupsTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 15, 0, 0, DateTimeKind.Local);

    [Theory]
    [InlineData("Radiohead", "R")]
    [InlineData("radiohead", "R")]
    [InlineData("Björk", "B")]
    [InlineData("Émilie Simon", "E")]
    [InlineData("Ｒａｄｉｏ", "R")]
    [InlineData("3776", "#")]
    [InlineData("!!!", "#")]
    [InlineData("", "#")]
    [InlineData("あいみょん", "あ")]
    [InlineData("きのこ帝国", "か")]
    [InlineData("ずっと真夜中でいいのに。", "さ")]
    [InlineData("ヨルシカ", "や")]
    [InlineData("ｶﾞｶﾞ", "か")]
    [InlineData("ルルティア", "ら")]
    [InlineData("ンダホ", "わ")]
    [InlineData("宇多田ヒカル", "Other")]
    [InlineData("Аквариум", "А")]
    public void IndexOf_FirstLetterOrKanaRow(string name, string expected) =>
        Assert.Equal(expected, AlbumGroups.IndexOf(name));

    [Fact]
    public void ArtistOrder_IgnoresLeadingThe() =>
        Assert.Equal("B", AlbumGroups.Of(Album(artist: "The Beatles"), AlbumSortOrder.Artist, Now));

    [Fact]
    public void TitleOrder_UsesTheTitle() =>
        Assert.Equal("K", AlbumGroups.Of(Album(title: "Kid A"), AlbumSortOrder.Title, Now));

    [Fact]
    public void YearOrders_GroupByYear()
    {
        Assert.Equal("2000", AlbumGroups.Of(Album(year: 2000), AlbumSortOrder.YearNewest, Now));
        Assert.Equal(AlbumGroups.UnknownYear, AlbumGroups.Of(Album(year: 0), AlbumSortOrder.YearOldest, Now));
    }

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(3, "This week")]
    [InlineData(20, "This month")]
    [InlineData(70, "October 2026")]
    public void RecentlyAdded_GroupsByAge(int daysAgo, string expected)
    {
        var added = Now.AddDays(-daysAgo).ToUniversalTime().Ticks;

        Assert.Equal(expected, AlbumGroups.Of(Album(addedTicks: added), AlbumSortOrder.RecentlyAdded, Now));
    }

    private static AlbumSummary Album(string artist = "Artist", string title = "Title", int year = 2020, long addedTicks = 0) =>
        new(1, $"{artist}|{title}", artist, title, year, 10, addedTicks);
}
