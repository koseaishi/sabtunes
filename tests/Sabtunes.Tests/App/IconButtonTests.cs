using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Sabtunes.App.Views;
using Path = System.Windows.Shapes.Path;

namespace Sabtunes.Tests.App;

/// <summary>
/// The buttons that are only an icon.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class IconButtonTests(WpfApplicationFixture wpf)
{
    [Theory]
    [InlineData(false, "PrimaryTextBrush", "AccentHoverBrush")]
    [InlineData(true, "AccentBrush", "AccentBrush")]
    public Task UnderThePointer_TheIconItselfLightsUp_UnlessItIsOn(bool isOn, string restingBrush, string expectedBrush) => wpf.RunAsync(() =>
    {
        var glyph = CreateButton(isOn);
        glyph.Content = "\uE711";
        var drawn = CreateButton(isOn);
        drawn.SetResourceReference(ContentControl.ContentProperty, "PlayIcon");
        drawn.SetResourceReference(ContentControl.ContentTemplateProperty, "PlayerIconTemplate");
        var window = new Window { Content = new StackPanel { Children = { glyph, drawn } } };
        try
        {
            OffScreen.Show(window);
            AssertIcons(window.FindResource(restingBrush));

            PutPointerOn(glyph);
            PutPointerOn(drawn);
            OffScreen.Flush(window);

            AssertIcons(window.FindResource(expectedBrush));
            Assert.Equal(Brushes.Transparent, VisualTreeSearch.FindDescendants<Border>(glyph).First().Background);
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;

        void AssertIcons(object brush)
        {
            Assert.Equal(brush, VisualTreeSearch.FindDescendants<TextBlock>(glyph).Single().GetValue(TextElement.ForegroundProperty));
            Assert.Equal(brush, VisualTreeSearch.FindDescendants<Path>(drawn).Single().Fill);
        }
    });

    // Coloured when on by a trigger of its own style, like shuffle and repeat.
    private static Button CreateButton(bool isOn)
    {
        var whenOn = new Trigger { Property = FrameworkElement.TagProperty, Value = true };
        whenOn.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("AccentBrush")));
        var style = new Style(typeof(Button), (Style)Application.Current.FindResource("IconButtonStyle"));
        style.Triggers.Add(whenOn);
        return new Button { Style = style, Tag = isOn };
    }

    // There is no pointer in a test, and WPF has no public way to pretend.
    private static void PutPointerOn(Button button)
    {
        var key = typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
        button.SetValue(Assert.IsType<DependencyPropertyKey>(key), true);
    }
}
