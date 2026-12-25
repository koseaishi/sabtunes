using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class AlbumHeaderPanelTests
{
    private const double CoverSize = 177;
    private const double TextHeight = 80;
    private const double ButtonSize = 28;

    [Fact]
    public void Layout_WidePanel_TextIsBesideTheCoverOnItsBottomEdge()
    {
        var layout = Arrange(width: 489);

        Assert.True(layout.Text.Left > layout.Cover.Right);
        Assert.True(layout.Text.Right <= layout.Button.Left);
        Assert.Equal(layout.Cover.Bottom, layout.Text.Bottom);
        Assert.Equal(CoverSize, layout.Height);
    }

    [Fact]
    public void Layout_NarrowPanel_TextIsBelowTheCoverAtFullWidth()
    {
        var layout = Arrange(width: 267);

        Assert.Equal(CoverSize, layout.Cover.Width);
        Assert.True(layout.Text.Top > layout.Cover.Bottom);
        Assert.Equal((0, 267), (layout.Text.Left, layout.Text.Width));
        Assert.Equal(layout.Text.Bottom, layout.Height);
    }

    [Fact]
    public void Layout_TextEndsBetweenTwoPixels_HeightIsWholePixels()
    {
        Assert.Equal(CoverSize + 12 + 81, Arrange(width: 267, textHeight: 80.3).Height);
    }

    [Fact]
    public void Layout_PanelNarrowerThanTheCover_ShrinksTheCoverAndKeepsTheButtonClear()
    {
        var layout = Arrange(width: 160);

        Assert.Equal(160 - ButtonSize, layout.Cover.Width);
        Assert.Equal(layout.Cover.Width, layout.Cover.Height);
        Assert.Equal(160, layout.Button.Right);
    }

    private static HeaderLayout Arrange(double width, double textHeight = TextHeight) => StaThread.Run(() =>
    {
        var cover = new Border();
        var text = new Border { Height = textHeight };
        var button = new Border { Width = ButtonSize, Height = ButtonSize };
        var panel = new AlbumHeaderPanel { CoverSize = CoverSize, Children = { cover, text, button } };

        panel.Measure(new Size(width, double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        return new HeaderLayout(PlaceOf(cover, panel), PlaceOf(text, panel), PlaceOf(button, panel), panel.DesiredSize.Height);
    });

    private static Rect PlaceOf(FrameworkElement child, Panel panel) => new(child.TranslatePoint(default, panel), child.RenderSize);

    private sealed record HeaderLayout(Rect Cover, Rect Text, Rect Button, double Height);
}
