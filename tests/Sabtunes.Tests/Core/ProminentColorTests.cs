using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Core;

public sealed class ProminentColorTests
{
    private static readonly byte[] Red = [20, 10, 220, 0];
    private static readonly byte[] Gray = [128, 128, 128, 0];
    private static readonly byte[] Black = [0, 0, 0, 0];

    [Fact]
    public void Find_MostlyGrayWithSomeRed_IsTheRed() =>
        Assert.Equal(new ThemeColor(255, 220, 10, 20), ProminentColor.Find(Pixels((Gray, 80), (Red, 20))));

    [Fact]
    public void Find_NoColors_IsTheAverageGray() =>
        Assert.Equal(new ThemeColor(255, 64, 64, 64), ProminentColor.Find(Pixels((Gray, 50), (Black, 50))));

    [Fact]
    public void Find_NoPixels_IsBlack() => Assert.Equal(new ThemeColor(255, 0, 0, 0), ProminentColor.Find([]));

    private static byte[] Pixels(params (byte[] Pixel, int Count)[] parts) =>
        parts.SelectMany(part => Enumerable.Repeat(part.Pixel, part.Count)).SelectMany(pixel => pixel).ToArray();
}
