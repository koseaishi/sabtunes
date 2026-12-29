using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class AlbumQueryTests
{
    private static readonly AlbumSummary Abbey = Album(1, "The Beatles", "Abbey Road", 1969);
    private static readonly AlbumSummary Kid = Album(2, "Radiohead", "Kid A", 2000);
    private static readonly AlbumSummary Bjork = Album(3, "Björk", "Homogenic", 1997);
    private static readonly AlbumSummary Utada = Album(4, "宇多田ヒカル", "ファントーム", 2016);
    private static readonly AlbumSummary NoYear = Album(5, "Aphex Twin", "Demos", 0);

    private static readonly AlbumSummary[] All = [Abbey, Kid, Bjork, Utada, NoYear];

    [Fact]
    public void BlankSearch_KeepsEverything() => Assert.Equal(5, Apply("  ").Count);

    [Fact]
    public void Search_MatchesTitleOrArtistIgnoringCase() => Assert.Equal([Kid], Apply("radio"));

    [Fact]
    public void Search_EveryWordMustMatch()
    {
        Assert.Equal([Abbey], Apply("beatles road"));
        Assert.Empty(Apply("beatles kid"));
    }

    [Fact]
    public void Search_IgnoresAccents() => Assert.Equal([Bjork], Apply("bjork"));

    [Fact]
    public void Search_IgnoresKanaTypeAndWidth()
    {
        Assert.Equal([Utada], Apply("ふぁんとーむ"));
        Assert.Equal([Utada], Apply("ﾌｧﾝﾄｰﾑ"));
    }

    [Fact]
    public void SortByArtist_IgnoresLeadingThe() =>
        Assert.Equal([NoYear, Abbey, Bjork, Kid, Utada], Apply("", AlbumSortOrder.Artist));

    [Fact]
    public void SortNewest_PutsUnknownYearsLast() =>
        Assert.Equal([Utada, Kid, Bjork, Abbey, NoYear], Apply("", AlbumSortOrder.YearNewest));

    [Fact]
    public void SortOldest_PutsUnknownYearsLast() =>
        Assert.Equal([Abbey, Bjork, Kid, Utada, NoYear], Apply("", AlbumSortOrder.YearOldest));

    [Fact]
    public void SortByArtistDescending_ReversesTheArtists() =>
        Assert.Equal([Utada, Kid, Bjork, Abbey, NoYear], Apply("", AlbumSortOrder.ArtistDescending));

    [Fact]
    public void Search_WithIndex_FindsAlbumsBySongTitleAndTrackArtist()
    {
        var index = AlbumSearchIndex.Build(All, new Dictionary<long, string>
        {
            [Kid.Id] = "Everything in Its Right Place\nRadiohead\nThe National Anthem\nRadiohead",
            [Utada.Id] = "道\n宇多田ヒカル\n忘却 featuring KOHH\nKOHH",
        });

        Assert.Equal([Kid], Apply("national anthem", index: index));
        Assert.Equal([Utada], Apply("kohh", index: index));
        Assert.Equal([Kid], Apply("radiohead place", index: index));
    }

    [Fact]
    public void Search_WithIndex_StillFindsByAlbumTitleAndArtist()
    {
        var index = AlbumSearchIndex.Build(All, new Dictionary<long, string>());

        Assert.Equal([Abbey], Apply("abbey", index: index));
        Assert.Equal([Bjork], Apply("bjork", index: index));
    }

    [Fact]
    public void Search_WordCannotSpanTwoFields()
    {
        // "Kid A" + "Radiohead" must not make "aradio" match.
        var index = AlbumSearchIndex.Build(All, new Dictionary<long, string>());

        Assert.Empty(Apply("aradio", index: index));
    }

    [Fact]
    public void Search_AlbumMissingFromIndex_IsFoundByItsOwnFields()
    {
        var index = AlbumSearchIndex.Build([Abbey], new Dictionary<long, string>());

        Assert.Equal([Kid], Apply("kid", index: index));
    }

    [Fact]
    public void SortByFormat_PutsLosslessFirst_AndMixedAndUnknownLast()
    {
        var mp3 = Kid with { Formats = AudioFormats.Mp3 };
        var flac = Utada with { Formats = AudioFormats.Flac16 };
        var bothFlacs = Bjork with { Formats = AudioFormats.Flac };
        var flac24 = NoYear with { Formats = AudioFormats.Flac24 };
        var mixed = Abbey with { Formats = AudioFormats.Flac16 | AudioFormats.Mp3 };
        var unknown = Abbey with { Id = 6 };

        var sorted = AlbumQuery.Apply([unknown, mixed, mp3, flac, bothFlacs, flac24], album => album, "", AlbumSortOrder.Format);

        Assert.Equal([flac24, bothFlacs, flac, mp3, mixed, unknown], sorted);
        Assert.Equal(
            ["FLAC 24-bit", "FLAC", "FLAC", "MP3", "Several formats", "Unknown format"],
            sorted.Select(album => AlbumGroups.Of(album, AlbumSortOrder.Format)));
    }

    private static IReadOnlyList<AlbumSummary> Apply(
        string search,
        AlbumSortOrder order = AlbumSortOrder.Artist,
        AlbumSearchIndex? index = null) =>
        AlbumQuery.Apply(All, album => album, search, order, index);

    private static AlbumSummary Album(long id, string artist, string title, int year) =>
        new(id, $"{artist}|{title}", artist, title, year, 10, DateAddedTicks: 0);
}
