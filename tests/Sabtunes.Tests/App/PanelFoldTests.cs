using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class PanelFoldTests(WpfApplicationFixture wpf)
{
    private const double SongWidth = 200;

    // Pixels. WPF predicts when a frame will show and may correct its animation clock slightly backwards under load.
    private const double ClockWobble = 5;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public Task SlideAway_FoldsOnceOutOfSight_AndTheSongFadesInFromNothing() => RunAsync(async (window, panel, barSong) =>
    {
        var fold = new PanelFold(window, panel, barSong, new Border());
        var opacities = new List<double>();
        void OnFrame(object? sender, EventArgs e)
        {
            if (barSong.IsVisible)
            {
                opacities.Add(barSong.Opacity);
            }
        }

        CompositionTarget.Rendering += OnFrame;
        fold.SlideAway(() => Fold(panel, barSong), SongWidth);
        Assert.True(panel.IsVisible);
        await WaitUntilAsync(() => opacities.Count > 3);
        CompositionTarget.Rendering -= OnFrame;

        Assert.False(panel.IsVisible);
        Assert.True(opacities[0] < 0.5, $"The song flashed at {opacities[0]} before fading in.");
    });

    [Fact]
    public Task SlideAway_PanelHiddenAndShownMeanwhile_LeavesItShownAndStillWorks() => RunAsync(async (window, panel, barSong) =>
    {
        var fold = new PanelFold(window, panel, barSong, new Border());
        var foldCount = 0;
        fold.SlideAway(() => foldCount++, SongWidth);
        await NextFrameAsync();
        panel.Visibility = Visibility.Collapsed;
        panel.Visibility = Visibility.Visible;
        await Task.Delay(700);
        Assert.Equal(0, foldCount);

        fold.SlideAway(() => foldCount++, SongWidth);
        await WaitUntilAsync(() => foldCount == 1);
    });

    [Fact]
    public Task SlideAway_MakesRoomForTheSongAlongTheWay() => RunAsync(async (window, panel, barSong) =>
    {
        var slot = new Border { Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        ((StackPanel)window.Content).Children.Add(slot);
        OffScreen.Flush(window);
        var widths = new List<double>();
        slot.SizeChanged += (_, e) => widths.Add(e.NewSize.Width);

        var isFolded = false;
        new PanelFold(window, panel, barSong, slot).SlideAway(() =>
        {
            slot.Width = SongWidth;
            Fold(panel, barSong);
            isFolded = true;
        }, SongWidth);
        await WaitUntilAsync(() => isFolded);

        Assert.Contains(widths, width => width is > SongWidth * 0.1 and < SongWidth * 0.9);
        Assert.DoesNotContain(widths.Zip(widths.Skip(1)), step => step.Second < step.First - ClockWobble);
        Assert.Equal(SongWidth, slot.ActualWidth, precision: 3);

        // Let go of afterwards, so a changed theme still gets through.
        OffScreen.Flush(window);
        slot.Width = 100;
        OffScreen.Flush(window);
        Assert.Equal(100, slot.ActualWidth, precision: 3);
    });

    private static void Fold(UIElement panel, UIElement barSong)
    {
        panel.Visibility = Visibility.Collapsed;
        barSong.Visibility = Visibility.Visible;
    }

    private static async Task NextFrameAsync()
    {
        var frame = new TaskCompletionSource();
        void OnFrame(object? sender, EventArgs e) => frame.TrySetResult();

        CompositionTarget.Rendering += OnFrame;
        await frame.Task.WaitAsync(Timeout);
        CompositionTarget.Rendering -= OnFrame;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(watch.Elapsed < Timeout, "Timed out waiting for the panel.");
            await Task.Delay(5);
        }
    }

    private Task RunAsync(Func<Window, FrameworkElement, FrameworkElement, Task> test) => wpf.RunAsync(async () =>
    {
        var panel = new Border { Height = 200, Background = Brushes.Gray };
        var barSong = new Border { Height = 40, Background = Brushes.White, Visibility = Visibility.Collapsed };
        var window = new Window { Width = 300, Height = 400, Content = new StackPanel { Children = { panel, barSong } } };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await test(window, panel, barSong);
        }
        finally
        {
            window.Close();
        }
    });
}
