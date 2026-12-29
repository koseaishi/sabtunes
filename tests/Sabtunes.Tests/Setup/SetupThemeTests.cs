using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.Setup;

/// <summary>
/// The setup cannot use the app's theme, so it repeats the standard colours.
/// </summary>
public sealed class SetupThemeTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Theory]
    [InlineData("WindowBackgroundBrush", ThemeKeys.WindowColor)]
    [InlineData("TitleBarBrush", ThemeKeys.TitleBarColor)]
    [InlineData("SeparatorBrush", ThemeKeys.SeparatorColor)]
    [InlineData("PrimaryTextBrush", ThemeKeys.TextColor)]
    [InlineData("SecondaryTextBrush", ThemeKeys.MutedTextColor)]
    [InlineData("AccentBrush", ThemeKeys.AccentColor)]
    [InlineData("ControlBackgroundBrush", ThemeKeys.ControlColor)]
    [InlineData("ControlBorderBrush", ThemeKeys.ControlBorderColor)]
    [InlineData("PanelBrush", ThemeKeys.PanelColor)]
    [InlineData("CaptionHoverBrush", ThemeKeys.CaptionHoverColor)]
    [InlineData("CloseHoverBrush", ThemeKeys.CloseHoverColor)]
    public void Colour_IsTheOneOfTheStandardTheme(string brush, string themeKey)
    {
        var resources = XDocument.Load(SetupAppPath()).Descendants();

        var colour = resources.Single(element => element.Attribute(Xaml + "Key")?.Value == brush).Attribute("Color")?.Value;

        Assert.Equal(Theme.Default.Values[themeKey], colour);
    }

    private static string SetupAppPath([CallerFilePath] string thisFile = "") =>
        Path.Join(Path.GetDirectoryName(thisFile), "..", "..", "..", "src", "Sabtunes.Setup", "App.xaml");
}
