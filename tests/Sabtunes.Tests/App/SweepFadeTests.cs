using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class SweepFadeTests(WpfApplicationFixture wpf)
{
    private const int Width = 200;
    private const int Height = 10;

    [Fact]
    public Task Start_TheLeftAppearsFirst_AndAllOfItIsThereInTheEnd() => wpf.RunAsync(async () =>
    {
        var element = new Painted { Width = Width, Height = Height };
        var window = new Window { Content = element, SizeToContent = SizeToContent.WidthAndHeight };
        OffScreen.Show(window);
        try
        {
            Assert.All(ReadOpacities(element), opacity => Assert.Equal(byte.MaxValue, opacity));

            element.Fade.Start();
            OffScreen.Flush(window);
            Assert.True(ReadOpacities(element)[^1] < 10);

            var wasHalfway = false;
            await LibraryWindow.WaitUntilAsync(() =>
            {
                var opacities = ReadOpacities(element);
                Assert.Equal(opacities.OrderDescending(), opacities);
                wasHalfway |= opacities[0] > 200 && opacities[^1] < 50;
                return !element.Fade.IsRunning;
            });
            OffScreen.Flush(window);

            Assert.True(wasHalfway);
            Assert.All(ReadOpacities(element), opacity => Assert.Equal(byte.MaxValue, opacity));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Stop_OnTheWay_ShowsAllOfItAtOnce() => wpf.RunAsync(() =>
    {
        var element = new Painted { Width = Width, Height = Height };
        var window = new Window { Content = element, SizeToContent = SizeToContent.WidthAndHeight };
        OffScreen.Show(window);
        try
        {
            element.Fade.Start();
            element.Fade.Stop();
            OffScreen.Flush(window);

            Assert.All(ReadOpacities(element), opacity => Assert.Equal(byte.MaxValue, opacity));
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;
    });

    private static byte[] ReadOpacities(Visual visual)
    {
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new int[Width];
        bitmap.CopyPixels(new Int32Rect(0, Height / 2, Width, 1), pixels, Width * sizeof(int), 0);

        // The outermost pixels may be shared with what is beside the element.
        return pixels[1..^1].Select(pixel => (byte)(pixel >>> 24)).ToArray();
    }

    private sealed class Painted : FrameworkElement
    {
        public Painted() => Fade = new SweepFade(this);

        public SweepFade Fade { get; }

        protected override void OnRender(DrawingContext drawingContext) =>
            Fade.Draw(drawingContext, () => drawingContext.DrawRectangle(Brushes.White, null, new Rect(RenderSize)));
    }
}
