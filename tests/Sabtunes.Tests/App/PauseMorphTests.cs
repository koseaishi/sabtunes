using System.Windows;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class PauseMorphTests
{
    private static readonly Rect LeftBar = new(0, 6, 3, 10);
    private static readonly Rect RightBar = new(4, 6, 3, 10);
    private static readonly Rect SilentBar = new(0, 13, 3, 3);

    [Fact]
    public void Start_IsTheBarsThemselves()
    {
        Assert.Equal(new BarPose(new(0, 6), new(3, 6), new(3, 16), new(0, 16)), PauseMorph.Left(LeftBar, 0));
        Assert.Equal(new BarPose(new(4, 6), new(7, 6), new(7, 16), new(4, 16)), PauseMorph.Right(RightBar, 0));
    }

    [Fact]
    public void End_IsOneTriangleInTheMiddle_HoweverHighTheBarsWere()
    {
        var left = PauseMorph.Left(LeftBar, 1);
        var right = PauseMorph.Right(new Rect(4, 13, 3, 3), 1);

        Assert.Equal((new Point(0, 4), new Point(0, 12)), (left.TopLeft, left.BottomLeft));
        Assert.Equal((left.TopRight, left.BottomRight), (right.TopLeft, right.BottomLeft));
        Assert.Equal((new Point(7, 8), new Point(7, 8)), (right.TopRight, right.BottomRight));
    }

    [Fact]
    public void Left_StretchesUpFirst_ThenLeavesTheGround()
    {
        var stretched = PauseMorph.Left(LeftBar, 0.3);
        Assert.True(stretched.TopLeft.Y < LeftBar.Top);
        Assert.Equal(LeftBar.Bottom, stretched.BottomLeft.Y);
        Assert.True(stretched.TopRight.X - stretched.TopLeft.X > stretched.BottomRight.X - stretched.BottomLeft.X);

        Assert.True(PauseMorph.Left(LeftBar, 0.6).BottomLeft.Y < LeftBar.Bottom);
    }

    [Fact]
    public void Poses_FollowEachOtherWithoutAJump()
    {
        const int Steps = 200;
        for (var step = 1; step <= Steps; step++)
        {
            var before = (step - 1.0) / Steps;
            var after = (double)step / Steps;
            AssertClose(PauseMorph.Left(LeftBar, before), PauseMorph.Left(LeftBar, after));
            AssertClose(PauseMorph.Right(RightBar, before), PauseMorph.Right(RightBar, after));
            AssertClose(PauseMorph.Left(SilentBar, before), PauseMorph.Left(SilentBar, after));
        }
    }

    [Fact]
    public void Fade_WaitsUntilTheBarsJoin()
    {
        Assert.Equal(0, PauseMorph.Fade(0.6));
        Assert.Equal(1, PauseMorph.Fade(1));
    }

    private static void AssertClose(BarPose before, BarPose after)
    {
        Assert.True((after.TopLeft - before.TopLeft).Length < 0.5);
        Assert.True((after.TopRight - before.TopRight).Length < 0.5);
        Assert.True((after.BottomRight - before.BottomRight).Length < 0.5);
        Assert.True((after.BottomLeft - before.BottomLeft).Length < 0.5);
    }
}
