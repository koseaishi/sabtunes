using System.Windows;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

/// <summary>When the volume meter asks for frames, in a real window off screen.</summary>
[Collection(WpfApplicationTests.Name)]
public sealed class VolumeMeterWindowTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task Minimized_StopsMeasuring_AndResumesWhenRestored() => RunAsync((window, meter) =>
    {
        Assert.True(meter.IsMeasuring);

        window.WindowState = WindowState.Minimized;
        OffScreen.Flush(window);
        Assert.False(meter.IsMeasuring);

        window.WindowState = WindowState.Normal;
        OffScreen.Flush(window);
        Assert.True(meter.IsMeasuring);
    });

    [Fact]
    public Task PausedWhileMinimized_ComesBackEmpty() => RunAsync((window, meter) =>
    {
        meter.Advance(new StereoLevel(1, 1), TimeSpan.Zero);

        window.WindowState = WindowState.Minimized;
        meter.IsActive = false;
        window.WindowState = WindowState.Normal;
        OffScreen.Flush(window);

        Assert.Equal((0, 0), meter.FillWidths);
        Assert.False(meter.IsMeasuring);
    });

    [Fact]
    public Task Closed_StopsMeasuring() => RunAsync((window, meter) =>
    {
        window.Close();
        OffScreen.Flush(window);

        Assert.False(meter.IsMeasuring);
    });

    private Task RunAsync(Action<Window, VolumeMeter> test) => wpf.RunAsync(() =>
    {
        var meter = new VolumeMeter { Maximum = 100, Value = 50, IsActive = true, LevelSource = () => new StereoLevel(1, 1) };
        var window = new Window { Width = 300, Height = 100, Content = meter };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            test(window, meter);
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;
    });
}
