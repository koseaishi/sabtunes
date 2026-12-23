using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class TrackSearchMatchTests
{
    private static readonly Track Anthem = Song("The National Anthem", "Radiohead");
    private static readonly Track Idioteque = Song("Idioteque", "Radiohead");
    private static readonly Track Feature = Song("忘却 featuring KOHH", "宇多田ヒカル, KOHH");

    [Fact]
    public void NoSearch_MatchesNothing() => Assert.False(new TrackSearchMatch("  ").IsMatch(Anthem, "Kid A", "Radiohead"));

    [Fact]
    public void WordsTheAlbumLacks_MustBeInTheSong()
    {
        var match = new TrackSearchMatch("radiohead anthem");

        Assert.True(match.IsMatch(Anthem, "Kid A", "Radiohead"));
        Assert.False(match.IsMatch(Idioteque, "Kid A", "Radiohead"));
    }

    [Fact]
    public void AlbumMatchedByItself_SongsWithAnyWordCount()
    {
        var match = new TrackSearchMatch("idioteque");

        Assert.True(match.IsMatch(Idioteque, "Idioteque (Single)", "Radiohead"));
        Assert.False(match.IsMatch(Anthem, "Idioteque (Single)", "Radiohead"));
    }

    [Fact]
    public void TrackArtistCounts_AndFoldingApplies() =>
        Assert.True(new TrackSearchMatch("ｋｏｈｈ").IsMatch(Feature, "BADモード", "宇多田ヒカル"));

    private static Track Song(string title, string artist) => TestTracks.Create($@"C:\M\{title}.flac") with { Title = title, Artist = artist };
}
