using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class AlbumGroupsTests
{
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
        Assert.Equal("B", AlbumGroups.Of(Album(artist: "The Beatles"), AlbumSortOrder.Artist));

    [Fact]
    public void YearOrders_GroupByYear()
    {
        Assert.Equal("2000", AlbumGroups.Of(Album(year: 2000), AlbumSortOrder.YearNewest));
        Assert.Equal(AlbumGroups.UnknownYear, AlbumGroups.Of(Album(year: 0), AlbumSortOrder.YearOldest));
    }

    private static AlbumSummary Album(string artist = "Artist", int year = 2020) =>
        new(1, $"{artist}|Title", artist, "Title", year, 10, DateAddedTicks: 0);
}
