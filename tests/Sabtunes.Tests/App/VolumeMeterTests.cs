using System.Windows;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

public sealed class VolumeMeterTests
{
    private const double Width = 104;

    [Fact]
    public void Fill_IsTheLevelTimesTheVolume() => StaThread.Run(() =>
    {
        var meter = CreateMeter(volume: 50);

        meter.Advance(new StereoLevel(1, 0.5), TimeSpan.Zero);
        Assert.Equal((50, 25), meter.FillWidths);

        meter.Value = 20;
        meter.Advance(new StereoLevel(1, 0.5), TimeSpan.Zero);
        Assert.Equal((20, 10), meter.FillWidths);
        return true;
    });

    [Fact]
    public void SetValueAt_FollowsThePointer_AndStopsAtTheEnds() => StaThread.Run(() =>
    {
        var meter = CreateMeter(volume: 0);

        meter.SetValueAt(52);
        Assert.Equal(50, meter.Value, precision: 6);

        meter.SetValueAt(-30);
        Assert.Equal(0, meter.Value);

        meter.SetValueAt(500);
        Assert.Equal(100, meter.Value);
        return true;
    });

    [Fact]
    public void PeakFall_JumpsUpAndFallsSteadilyToSilence()
    {
        var shown = PeakFall.Next(default, new StereoLevel(0.8, 0.3), TimeSpan.FromMilliseconds(16));
        Assert.Equal(new StereoLevel(0.8, 0.3), shown);

        shown = PeakFall.Next(shown, default, TimeSpan.FromMilliseconds(100));
        Assert.Equal(0.6, shown.Left, precision: 6);
        Assert.Equal(0.1, shown.Right, precision: 6);

        Assert.Equal(default, PeakFall.Next(shown, default, TimeSpan.FromSeconds(1)));
    }

    private static VolumeMeter CreateMeter(double volume)
    {
        var meter = new VolumeMeter { Minimum = 0, Maximum = 100, Value = volume, BarHeight = 4, MarkerWidth = 4 };
        meter.Measure(new Size(Width, 20));
        meter.Arrange(new Rect(0, 0, Width, 20));
        return meter;
    }
}
