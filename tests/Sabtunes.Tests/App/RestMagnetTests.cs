using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

public sealed class RestMagnetTests
{
    private const double RowHeight = 40;
    private const double Notch = 3 * RowHeight;
    private const double Rest = 400;

    private readonly RestMagnet _magnet = new();
    private TimeSpan _now = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(Rest - Notch - RowHeight, Notch)] // a row short
    [InlineData(Rest - RowHeight, Notch)] // two rows past
    [InlineData(Rest + Notch + RowHeight, -Notch)] // back from below, a row short
    public void FindTarget_ComingBackNearTheRestingPlace_EndsThere(double start, double movement) =>
        Assert.Equal(Rest, Push(start, movement));

    [Theory]
    [InlineData(Rest, -Notch)]
    [InlineData(Rest, 5)]
    [InlineData(Rest - RowHeight, -5)]
    [InlineData(0, Notch)]
    public void FindTarget_LeavingOrStillFarAway_MovesFreely(double start, double movement) =>
        Assert.Equal(start + movement, Push(start, movement));

    [Theory]
    [InlineData(1e-9, -Notch)]
    [InlineData(-1e-9, Notch)]
    public void FindTarget_LeavingFromARoundedRestingPlace_MovesFreely(double error, double movement) =>
        Assert.Equal(Rest + movement, Push(Rest + error, movement));

    [Fact]
    public void FindTarget_PushingOnWithoutAPause_BreaksFree()
    {
        Assert.Equal(Rest, Push(Rest - RowHeight, Notch));

        Assert.Equal(Rest + Notch, Push(Rest, Notch));
    }

    [Fact]
    public void FindTarget_SmallPushesWithoutAPause_AreHeldForAWhile()
    {
        Push(Rest - RowHeight, RowHeight);

        Assert.Equal(Rest, Push(Rest, RowHeight));
        Assert.Equal(Rest, Push(Rest, 3 * RowHeight));
        Assert.Equal(Rest + RowHeight, Push(Rest, RowHeight));
    }

    [Fact]
    public void FindTarget_AfterAPauseAtTheRestingPlace_MovesFreely()
    {
        Push(Rest - RowHeight, Notch);
        _now += TimeSpan.FromSeconds(1);

        Assert.Equal(Rest + 5, Push(Rest, 5));
    }

    private double Push(double start, double movement)
    {
        _now += TimeSpan.FromMilliseconds(50);
        return _magnet.FindTarget(start, movement, Rest, RowHeight, _now);
    }
}
