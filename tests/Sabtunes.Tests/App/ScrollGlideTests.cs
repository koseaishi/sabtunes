using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class ScrollGlideTests
{
    private static readonly TimeSpan Friction = TimeSpan.FromMilliseconds(85);

    [Fact]
    public void Advance_SlowsDownTowardsTheTarget()
    {
        var glide = new ScrollGlide(Friction) { Position = 200, Target = 0 };

        glide.Advance(TimeSpan.FromMilliseconds(16));
        var firstStep = 200 - glide.Position;
        var afterFirst = glide.Position;
        glide.Advance(TimeSpan.FromMilliseconds(16));

        Assert.InRange(afterFirst - glide.Position, 0.01, firstStep - 0.01);
    }

    [Fact]
    public void Advance_FrameRateDoesNotChangeThePath()
    {
        var smooth = new ScrollGlide(Friction) { Position = 200, Target = 0 };
        var choppy = new ScrollGlide(Friction) { Position = 200, Target = 0 };

        smooth.Advance(TimeSpan.FromMilliseconds(20));
        smooth.Advance(TimeSpan.FromMilliseconds(20));
        choppy.Advance(TimeSpan.FromMilliseconds(40));

        Assert.Equal(choppy.Position, smooth.Position, precision: 6);
    }

    [Fact]
    public void Advance_LongEnough_FinishesExactlyOnTheTarget()
    {
        var glide = new ScrollGlide(Friction) { Position = 0, Target = 96 };

        glide.Advance(TimeSpan.FromSeconds(1));

        Assert.True(glide.IsFinished);
        Assert.Equal(96, glide.Position);
    }
}
