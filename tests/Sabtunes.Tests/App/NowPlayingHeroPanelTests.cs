using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class NowPlayingHeroPanelTests
{
    private const double CaptionHeight = 80;
    private const double Padding = 10;

    [Fact]
    public void Layout_TallViewport_CoverSpansTheFullWidth()
    {
        var layout = Arrange(width: 300, viewportHeight: 400);

        Assert.Equal(300, layout.CoverSize);
        Assert.Equal(400, layout.TotalHeight);
    }

    [Fact]
    public void Layout_ShortViewport_ShrinksTheCoverSoTheCaptionStillFits()
    {
        var layout = Arrange(width: 300, viewportHeight: 250);

        Assert.Equal(250 - CaptionHeight - (2 * Padding), layout.CoverSize);
        Assert.Equal(250, layout.TotalHeight);
    }

    [Fact]
    public void FullHeight_NarrowerPanel_IsLowerByTheWidthLost()
    {
        Assert.Equal(300 + CaptionHeight + (2 * Padding), Arrange(width: 300, viewportHeight: 250).FullHeight);
        Assert.Equal(200 + CaptionHeight + (2 * Padding), Arrange(width: 200, viewportHeight: 250).FullHeight);
    }

    [Fact]
    public void Layout_ViewportBelowCompactHeight_KeepsTheSmallestCover()
    {
        var layout = Arrange(width: 300, viewportHeight: 50);

        Assert.True(layout.CoverSize > 0);
        Assert.Equal(layout.CompactHeight, layout.TotalHeight);
    }

    private static HeroLayout Arrange(double width, double viewportHeight) => StaThread.Run(() =>
    {
        var cover = new Border();
        var panel = new NowPlayingHeroPanel { Margin = new Thickness(Padding), ViewportHeight = viewportHeight };
        panel.Children.Add(cover);
        panel.Children.Add(new Border { Height = CaptionHeight });

        panel.Measure(new Size(width + (2 * Padding), double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        return new HeroLayout(cover.ActualHeight, panel.DesiredSize.Height, panel.FullHeight, panel.CompactHeight);
    });

    private sealed record HeroLayout(double CoverSize, double TotalHeight, double FullHeight, double CompactHeight);
}
