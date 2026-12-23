using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class AlbumKeysTests
{
    [Fact]
    public void Create_DifferentCaseAndWhitespace_ReturnsSameKey()
    {
        var first = AlbumKeys.Create("Radiohead", "OK Computer");
        var second = AlbumKeys.Create("  radiohead ", "ok computer  ");

        Assert.Equal(first, second);
    }

    [Fact]
    public void Create_TextShiftedBetweenArtistAndTitle_ReturnsDifferentKeys()
    {
        var first = AlbumKeys.Create("A", "BC");
        var second = AlbumKeys.Create("AB", "C");

        Assert.NotEqual(first, second);
    }
}
