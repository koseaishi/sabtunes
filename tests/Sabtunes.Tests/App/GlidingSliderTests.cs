using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class GlidingSliderTests(WpfApplicationFixture wpf)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public Task Value_ChangedFarAway_KnobPassesThroughTheMiddleAndArrives() => RunAsync(async slider =>
    {
        slider.Value = 90;
        Assert.Equal(90, slider.Value);
        Assert.Equal(10, slider.ShownValue, precision: 6);

        var seen = new List<double>();
        await WaitForArrivalAsync(slider, () => seen.Add(slider.ShownValue));

        Assert.Equal(90, slider.ShownValue, precision: 6);
        Assert.Contains(seen, value => value is > 15 and < 85);
        Assert.Equal(seen.Order(), seen);
    });

    [Fact]
    public Task Maximum_AnotherTrack_KnobLeavesFromTheSamePlace() => RunAsync(async slider =>
    {
        slider.Maximum = 200;
        Assert.Equal(20, slider.ShownValue, precision: 6);

        await WaitForArrivalAsync(slider, () => { });
        Assert.Equal(10, slider.ShownValue, precision: 6);
    });

    [Fact]
    public Task Drag_CatchesTheKnobWhereItIs_AndKeepsItUnderThePointer() => RunAsync(slider =>
    {
        slider.Value = 90;
        slider.RaiseEvent(new DragStartedEventArgs(0, 0));
        Assert.Equal(10, slider.Value, precision: 6);

        slider.Value = 60;
        Assert.Equal(60, slider.ShownValue);
        Assert.False(slider.IsGliding);

        slider.RaiseEvent(new DragCompletedEventArgs(0, 0, false));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Scrubbing_FollowsMuchFasterThanAClick(bool isHeldElsewhere) => RunAsync(async slider =>
    {
        slider.Value = 90;
        var click = await TimeArrivalAsync(slider);

        if (isHeldElsewhere)
        {
            slider.IsHeld = true;
        }
        else
        {
            slider.CaptureMouse();
        }

        slider.Value = 10;
        var scrub = await TimeArrivalAsync(slider);
        slider.ReleaseMouseCapture();

        Assert.True(scrub < click / 2, $"Scrubbing took {scrub.TotalMilliseconds:0} ms, a click {click.TotalMilliseconds:0} ms.");
    });

    private static async Task<TimeSpan> TimeArrivalAsync(GlidingSlider slider)
    {
        var watch = Stopwatch.StartNew();
        await WaitForArrivalAsync(slider, () => { });
        return watch.Elapsed;
    }

    private static async Task WaitForArrivalAsync(GlidingSlider slider, Action onStep)
    {
        var watch = Stopwatch.StartNew();
        while (slider.IsGliding)
        {
            Assert.True(watch.Elapsed < Timeout, "The knob never arrived.");
            await Task.Delay(5);
            onStep();
        }
    }

    private Task RunAsync(Func<GlidingSlider, Task> test) => wpf.RunAsync(async () =>
    {
        var slider = new GlidingSlider { Maximum = 100, Value = 10 };
        var window = new Window { Width = 600, Height = 100, Content = slider };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            Assert.False(slider.IsGliding);
            await test(slider);
        }
        finally
        {
            window.Close();
        }
    });
}
