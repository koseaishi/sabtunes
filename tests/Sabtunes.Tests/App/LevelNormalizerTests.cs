using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.App;

public sealed class LevelNormalizerTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1 / 60.0);

    [Fact]
    public void Next_SameMusicQuieter_MovesTheSame()
    {
        var loud = ShowBeats(high: 0.8, low: 0.4);
        var quiet = ShowBeats(high: 0.04, low: 0.02);

        Assert.Equal(loud.High, quiet.High, precision: 6);
        Assert.Equal(loud.Low, quiet.Low, precision: 6);
        Assert.True(quiet.High - quiet.Low > 0.4);
    }

    [Fact]
    public void Next_VeryLoudMusic_StillMovesAndLeavesRoomAbove()
    {
        var (high, low) = ShowBeats(high: 1, low: 0.93);

        Assert.True(high < 0.95);
        Assert.True(high - low > 0.3);
    }

    [Theory]
    [InlineData(0.003, 0.7, 0.35)]
    [InlineData(0.7, 0.012, 0.006)]
    public void Next_MuchLouderOrQuieterPart_MovesAgainWithinSeconds(double before, double high, double low)
    {
        var normalizer = new LevelNormalizer();
        ShowBeats(normalizer, before, before);

        // About three seconds
        var (shownHigh, shownLow) = ShowBeats(normalizer, high, low, parts: 24);

        Assert.True(shownHigh - shownLow > 0.35, $"Moved between {shownLow} and {shownHigh}.");
    }

    [Fact]
    public void Next_SteadyTone_RestsInTheMiddle()
    {
        var (high, low) = ShowBeats(high: 0.5, low: 0.5);

        Assert.Equal(high, low, precision: 6);
        Assert.InRange(high, 0.3, 0.6);
    }

    [Fact]
    public void Next_Silence_ShowsNothing()
    {
        var normalizer = new LevelNormalizer();
        Assert.Equal(default, normalizer.Next(default, Frame));

        normalizer.Next(new StereoLevel(0.5, 0.5), Frame);
        Assert.Equal(default, normalizer.Next(new StereoLevel(0.0005, 0.0005), Frame));
    }

    [Fact]
    public void Next_MusicOnOneSide_ShowsOnThatSide()
    {
        var shown = new LevelNormalizer().Next(new StereoLevel(0.5, 0), Frame);

        Assert.True(shown.Left > 0);
        Assert.Equal(0, shown.Right);
    }

    // Four beats a second for ten seconds; what the last loud and the last quiet moment look like.
    private static (double High, double Low) ShowBeats(double high, double low) => ShowBeats(new LevelNormalizer(), high, low);

    private static (double High, double Low) ShowBeats(LevelNormalizer normalizer, double high, double low, int parts = 76)
    {
        const int FramesPerPart = 8;
        double shownHigh = 0, shownLow = 0;
        for (var part = 0; part < parts; part++)
        {
            for (var frame = 0; frame < FramesPerPart; frame++)
            {
                shownHigh = part % 2 == 0 ? normalizer.Next(new StereoLevel(high, high), Frame).Left : shownHigh;
                shownLow = part % 2 == 1 ? normalizer.Next(new StereoLevel(low, low), Frame).Left : shownLow;
            }
        }

        return (shownHigh, shownLow);
    }
}
