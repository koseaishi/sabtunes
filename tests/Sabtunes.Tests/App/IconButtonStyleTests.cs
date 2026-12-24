using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class IconButtonStyleTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task AccessibleName_IsTheToolTip_NotTheIcon() => wpf.RunAsync(() =>
    {
        var button = new Button
        {
            Style = (Style)Application.Current.FindResource("IconButtonStyle"),
            Content = Application.Current.FindResource("NextIcon"),
            ToolTip = "Next",
        };

        Assert.Equal("Next", new ButtonAutomationPeer(button).GetName());

        button.ToolTip = "Skip";
        Assert.Equal("Skip", new ButtonAutomationPeer(button).GetName());
        return Task.CompletedTask;
    });

    [Fact]
    public Task ToolTip_IsNotWrittenInTheIconFont() => wpf.RunAsync(() =>
    {
        var toolTip = new ToolTip { Content = "Shuffle: on" };
        var button = new Button
        {
            Style = (Style)Application.Current.FindResource("IconButtonStyle"),
            ToolTip = toolTip,
        };
        toolTip.PlacementTarget = button;
        var window = new Window { Width = 100, Height = 100, Content = button };
        OffScreen.Show(window);
        try
        {
            toolTip.IsOpen = true;
            OffScreen.Flush(window);

            Assert.NotEqual(button.FontFamily, toolTip.FontFamily);
            Assert.NotEqual(button.FontSize, toolTip.FontSize);
        }
        finally
        {
            toolTip.IsOpen = false;
            window.Close();
        }

        return Task.CompletedTask;
    });
}
