using System.Windows;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class TileShiftTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(10);

    [Fact]
    public void Advance_SetsOffGentlyAndNeverOvershoots()
    {
        var shift = new TileShift { Offset = new Vector(300, -200) };
        var steps = new List<double>();

        // Much shorter than a frame, to see the shape of the movement however quick it is.
        var moment = TimeSpan.FromMilliseconds(2);
        while (!shift.IsFinished)
        {
            var before = shift.Offset;
            shift.Advance(moment);
            Assert.True(shift.Offset is { X: >= 0, Y: <= 0 });
            steps.Add((before - shift.Offset).Length);
            Assert.True(steps.Count < 500, "The tile never came to rest.");
        }

        var fastest = steps.IndexOf(steps.Max());
        Assert.InRange(fastest, 2, steps.Count / 2);
        Assert.True(steps[0] < steps[fastest] / 2);
    }

    [Fact]
    public void Advance_FrameRateDoesNotChangeThePath()
    {
        var smooth = new TileShift { Offset = new Vector(300, 0) };
        var choppy = new TileShift { Offset = new Vector(300, 0) };

        smooth.Advance(Frame);
        smooth.Advance(Frame);
        choppy.Advance(Frame * 2);

        Assert.Equal(choppy.Offset.X, smooth.Offset.X, precision: 6);
    }

    [Fact]
    public void ChangeSpacing_WhileTheMouseMovesOn_EndsUpRightBehindIt()
    {
        const double MousePerFrame = 10;
        var shift = new TileShift { Offset = new Vector(50, 0) };
        shift.ChangeSpacing();

        for (var time = TimeSpan.Zero; time < TimeSpan.FromMilliseconds(400); time += Frame)
        {
            var before = shift.Offset.X;
            shift.Offset += new Vector(MousePerFrame, 0);
            shift.Advance(Frame);

            // Never a leap, neither at first nor when it catches up.
            Assert.InRange(before + MousePerFrame - shift.Offset.X, 0, 2.5 * MousePerFrame);
        }

        Assert.False(shift.IsChangingSpacing);
        Assert.InRange(shift.Offset.X, 0, 2 * MousePerFrame);
    }

    [Theory]
    [InlineData(100, 1, 1)]
    [InlineData(900, 0, 0.2)]
    public void FindOpacity_OnlyFadesFarTravellersOnTheWay(double distance, double lowest, double highest)
    {
        const double TileWidth = 200;
        var shift = new TileShift { Offset = new Vector(distance, 0) };
        shift.SetOff(Frame);
        shift.Advance(Frame);
        Assert.Equal(1, shift.FindOpacity(TileWidth));

        var faintest = 1.0;
        while (!shift.IsFinished)
        {
            shift.Advance(TimeSpan.FromMilliseconds(2));
            faintest = Math.Min(faintest, shift.FindOpacity(TileWidth));
        }

        Assert.InRange(faintest, lowest, highest);
        Assert.Equal(1, shift.FindOpacity(TileWidth));
    }

    [Theory]
    [InlineData(nameof(TileTravel.IntoView))]
    [InlineData(nameof(TileTravel.OutOfView))]
    public void FindOpacity_OneEndOutOfView_IsInvisibleOnThatHalfOfTheWay(string travel)
    {
        const double Distance = 100;
        var isLeaving = travel == nameof(TileTravel.OutOfView);
        var shift = new TileShift { Offset = new Vector(0, Distance), Travel = Enum.Parse<TileTravel>(travel) };
        shift.SetOff(Frame);
        shift.Advance(Frame);
        Assert.Equal(isLeaving ? 1 : 0, shift.FindOpacity(tileWidth: 200));

        while (true)
        {
            shift.Advance(TimeSpan.FromMilliseconds(2));
            if (shift.IsFinished)
            {
                break;
            }

            var isFirstHalf = shift.Offset.Length > Distance / 2;
            Assert.Equal(isLeaving == isFirstHalf, shift.FindOpacity(tileWidth: 200) > 0);
        }
    }

    [Fact]
    public void Advance_FollowingADrag_StaysAboutOneFrameBehind()
    {
        const double PixelsPerFrame = 16;
        var frame = TimeSpan.FromSeconds(1 / 60.0);
        var shift = new TileShift { SpringRate = TileShift.FollowRate };
        shift.SetOff(TimeSpan.Zero);
        for (var i = 0; i < 60; i++)
        {
            shift.Offset -= new Vector(PixelsPerFrame, 0);
            shift.Advance(frame);
        }

        Assert.InRange(shift.Offset.Length, 0, PixelsPerFrame);
    }

    [Fact]
    public void Advance_WithADelay_WaitsAndThenTakesTheSamePath()
    {
        var delayed = new TileShift { Offset = new Vector(300, 0) };
        var prompt = new TileShift { Offset = new Vector(300, 0) };
        delayed.SetOff(Frame * 1.5);

        delayed.Advance(Frame);
        Assert.Equal(300, delayed.Offset.X);

        delayed.Advance(Frame);
        prompt.Advance(Frame * 0.5);
        Assert.Equal(prompt.Offset.X, delayed.Offset.X, precision: 6);
    }

    [Fact]
    public void Offset_ChangedAlongTheWay_KeepsTheSpeed()
    {
        var shift = new TileShift { Offset = new Vector(300, 0) };
        for (var i = 0; i < 5; i++)
        {
            shift.Advance(Frame);
        }

        var rested = new TileShift { Offset = shift.Offset + new Vector(50, 0) };
        shift.Offset += new Vector(50, 0);
        shift.Advance(Frame);
        rested.Advance(Frame);

        Assert.True(shift.Offset.X < rested.Offset.X);
    }
}
