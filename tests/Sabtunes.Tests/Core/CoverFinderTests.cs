using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Core;

public sealed class CoverFinderTests
{
    private const string Folder = "AFX - Analord 08 (2005) [FLAC]";

    [Fact]
    public void Rank_NamedAfterTheRelease_BeatsPlainImages_AndPngCounts()
    {
        var ranked = CoverFinder.Rank(Images("photo.jpg", "Analord 08.png"), "Analord 08", Folder);

        Assert.Equal([@"C:\a\Analord 08.png", @"C:\a\photo.jpg"], ranked);
    }

    [Fact]
    public void Rank_CoverWords_BeatTheReleaseName()
    {
        var ranked = CoverFinder.Rank(Images("Analord 08.jpg", "Folder.png", "front cover.jpg"), "Analord 08", Folder);

        Assert.Equal([@"C:\a\Folder.png", @"C:\a\front cover.jpg", @"C:\a\Analord 08.jpg"], ranked);
    }

    [Fact]
    public void Rank_NeverPicksTheBackOrInlay_AndDiscScansComeLast()
    {
        var ranked = CoverFinder.Rank(Images("Back.jpg", "inlay.png", "tray_inside.jpg", "CD.jpg", "photo.jpg"), null, Folder);

        Assert.Equal([@"C:\a\photo.jpg", @"C:\a\CD.jpg"], ranked);
    }

    [Fact]
    public void Rank_ANearerFolderWinsBetweenEqualNames_ButAGoodNameInScansBeatsAPlainOne()
    {
        var candidates = new[]
        {
            new CoverCandidate(@"C:\a\Scans\cover.jpg", CoverPlace.Subfolder),
            new CoverCandidate(@"C:\a\cover.jpg", CoverPlace.AlbumFolder),
            new CoverCandidate(@"C:\a\Scans\front.jpg", CoverPlace.Subfolder),
            new CoverCandidate(@"C:\a\photo.jpg", CoverPlace.AlbumFolder),
        };

        var ranked = CoverFinder.Rank(candidates, null, Folder);

        Assert.Equal([@"C:\a\cover.jpg", @"C:\a\Scans\cover.jpg", @"C:\a\Scans\front.jpg", @"C:\a\photo.jpg"], ranked);
    }

    [Theory]
    [InlineData("CD1", true)]
    [InlineData("Disc 2", true)]
    [InlineData("disk 1 - Live", true)]
    [InlineData("CD-2", true)]
    [InlineData("Discography", false)]
    [InlineData("Scans", false)]
    public void IsDiscFolder_KnowsDiscFolders(string name, bool isDisc) =>
        Assert.Equal(isDisc, CoverFinder.IsDiscFolder(name));

    private static CoverCandidate[] Images(params string[] names) =>
        names.Select(name => new CoverCandidate(@"C:\a\" + name, CoverPlace.AlbumFolder)).ToArray();
}
