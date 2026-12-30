using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// The times beside the seek bar.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class CentredDigitsTests(WpfApplicationFixture wpf)
{
    [Theory]
    [InlineData("Segoe UI", 13, 18)]
    [InlineData("Segoe UI", 14, 44)]
    [InlineData("Yu Gothic UI", 13, 18)]
    [InlineData("Consolas", 16, 21)]
    public Task Arrange_AnyFont_DigitsAreAsFarFromTheTopAsFromTheBottom(string font, double size, double height) => wpf.RunAsync(() =>
    {
        var text = new TextBlock { Text = "4:04", FontFamily = new FontFamily(font), FontSize = size };
        var centred = new CentredDigits { Child = text };
        centred.Measure(new Size(100, height));
        centred.Arrange(new Rect(0, 0, 100, height));

        var baseline = text.TranslatePoint(new Point(0, text.BaselineOffset), centred).Y;
        var capitals = new Typeface(font).CapsHeight * size;
        Assert.Equal(Math.Round(baseline), baseline, 0.01);
        Assert.InRange(baseline - capitals - (height - baseline), -1, 1);
        return Task.CompletedTask;
    });
}
