using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class TimeWindowTests
{
    private readonly TimeWindow _window = new();

    public TimeWindowTests() => _window.Resize(100);

    [Fact]
    public void Zoom_KeepsTheMomentUnderThePointerInPlace()
    {
        _window.Zoom(moment: 25, factor: 0.5);

        Assert.Equal((12.5, 50), (_window.Start, _window.Seconds));
    }

    [Fact]
    public void Zoom_StopsAtTwoSeconds_AndAtTheWholeSong()
    {
        _window.Zoom(60, 0.0001);
        Assert.Equal(2, _window.Seconds);

        _window.Zoom(60, 10000);
        Assert.Equal((0, 100), (_window.Start, _window.Seconds));
    }

    [Fact]
    public void Pan_StopsAtBothEnds()
    {
        _window.Zoom(50, 0.2);

        _window.Pan(1000);
        Assert.Equal(80, _window.Start);

        _window.Pan(-1000);
        Assert.Equal(0, _window.Start);
    }

    [Fact]
    public void PlayTo_PastTheMiddle_MovesAlong()
    {
        _window.Zoom(0, 0.1);
        PlayFrom(0, to: 4);
        Assert.Equal(0, _window.Start);

        PlayFrom(4, to: 25);
        Assert.Equal(20, _window.Start, 0.2);
    }

    [Fact]
    public void PlayTo_WhileLookingElsewhere_StaysPut()
    {
        _window.Zoom(0, 0.1);
        _window.Pan(50);

        PlayFrom(0, to: 20);

        Assert.Equal(50, _window.Start);
    }

    [Fact]
    public void SeekTo_OutOfSight_GlidesThereWithTheWindow()
    {
        _window.Zoom(0, 0.1);

        _window.SeekTo(70);
        Assert.Equal((0, 0), (_window.Start, _window.Position));

        Advance(milliseconds: 70);
        Assert.InRange(_window.Position, 40, 50);
        Assert.InRange(_window.Start, 35, 45);
        Assert.True(_window.Contains(_window.Position));

        Advance(milliseconds: 1000);
        Assert.Equal((65, 70), (_window.Start, _window.Position));
        Assert.False(_window.IsGliding);
    }

    [Fact]
    public void SeekTo_InSight_LeavesTheWindow()
    {
        _window.Zoom(0, 0.1);

        _window.SeekTo(9);
        Advance(milliseconds: 1000);

        Assert.Equal((0, 9), (_window.Start, _window.Position));
    }

    [Fact]
    public void PutAt_AfterLookingElsewhere_LeavesTheWindow()
    {
        _window.SeekTo(20);
        _window.Zoom(0, 0.1);
        _window.Pan(50);

        _window.PutAt(55);
        _window.PutAt(22);
        _window.PlayTo(22.1);

        Assert.Equal(50, _window.Start);
    }

    [Fact]
    public void AnotherSong_DrawsThePositionWhereItWas_AndGlidesFromThere()
    {
        _window.SeekTo(50);
        Advance(milliseconds: 1000);

        _window.Resize(200);
        _window.SeekTo(0);
        Assert.Equal(100, _window.Position);

        Advance(milliseconds: 1000);
        Assert.Equal(0, _window.Position);
    }

    [Fact]
    public void Resize_KeepsShowingAll()
    {
        _window.Resize(200);

        Assert.Equal((0, 200), (_window.Start, _window.Seconds));
    }

    private void Advance(double milliseconds) =>
        _window.Advance(TimeSpan.FromMilliseconds(milliseconds), TimeSpan.FromMilliseconds(70));

    private void PlayFrom(double from, double to)
    {
        for (var position = from; position <= to; position += 0.1)
        {
            _window.PlayTo(position);
        }
    }
}
