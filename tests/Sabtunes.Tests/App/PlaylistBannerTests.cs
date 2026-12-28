using System.Windows;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.App;

public sealed class PlaylistBannerTests
{
    private const int Precision = 6;

    [Theory]
    [InlineData(1, 360)]
    [InlineData(2, 360)]
    [InlineData(2, 1200)]
    [InlineData(9, 360)]
    [InlineData(9, 1200)]
    public void GetScale_AnyWidth_FillsTheWholeBanner(int coverCount, double width)
    {
        var banner = new Size(width, 232);
        var spiral = FibonacciSpiral.CreateWide(coverCount);

        var scale = PlaylistBanner.GetScale(spiral, banner);

        Assert.True(Math.Round(spiral.Width * scale, Precision) >= banner.Width);
        Assert.True(Math.Round(spiral.Height * scale, Precision) >= banner.Height);
    }
}
