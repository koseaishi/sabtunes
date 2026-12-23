using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class UpwardScrollGestureTests
{
    private readonly UpwardScrollGesture _gesture = new();

    [Fact]
    public void PixelsPerSecond_SingleStep_IsZero()
    {
        _gesture.Add(48, TimeSpan.FromSeconds(5));

        Assert.Equal(0, _gesture.PixelsPerSecond);
    }

    [Fact]
    public void PixelsPerSecond_SeveralSteps_IsTheSpeedSinceTheFirst()
    {
        _gesture.Add(48, TimeSpan.FromSeconds(5));
        _gesture.Add(48, TimeSpan.FromSeconds(5.1));
        _gesture.Add(48, TimeSpan.FromSeconds(5.2));

        Assert.Equal(480, _gesture.PixelsPerSecond, precision: 6);
    }

    [Fact]
    public void Reset_NextStepStartsANewGesture()
    {
        _gesture.Add(48, TimeSpan.FromSeconds(5));
        _gesture.Add(48, TimeSpan.FromSeconds(5.1));

        _gesture.Reset();
        _gesture.Add(48, TimeSpan.FromSeconds(9));

        Assert.Equal(0, _gesture.PixelsPerSecond);
    }

    [Fact]
    public void Add_AfterAPause_StartsANewGesture()
    {
        _gesture.Add(48, TimeSpan.FromSeconds(5));
        _gesture.Add(48, TimeSpan.FromSeconds(5.1));

        Assert.False(_gesture.IsMovingAt(TimeSpan.FromSeconds(6)));
        _gesture.Add(48, TimeSpan.FromSeconds(6));

        Assert.Equal(0, _gesture.PixelsPerSecond);
    }

    [Fact]
    public void PixelsPerSecond_FastStartThenSlow_IsTheSlowSpeed()
    {
        for (var step = 0; step <= 5; step++)
        {
            _gesture.Add(24, TimeSpan.FromMilliseconds(step * 20));
        }

        for (var step = 1; step <= 4; step++)
        {
            _gesture.Add(5, TimeSpan.FromMilliseconds(100 + (step * 100)));
        }

        Assert.Equal(50, _gesture.PixelsPerSecond, precision: 6);
    }

    [Fact]
    public void PixelsPerSecond_TwoWheelNotchesJustWithinAPause_CountsBoth()
    {
        _gesture.Add(48, TimeSpan.FromMilliseconds(0));
        _gesture.Add(48, TimeSpan.FromMilliseconds(180));

        Assert.InRange(_gesture.PixelsPerSecond, 200, 300);
    }
}
