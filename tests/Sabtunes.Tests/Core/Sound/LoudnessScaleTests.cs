using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Tests.Core.Sound;

public sealed class LoudnessScaleTests
{
    [Fact]
    public void LoudSongWithSmallDifferences_StillHasHighAndLowParts()
    {
        // Between 0.6 and 0.9, as in songs mastered to be loud all the way through.
        var levels = Enumerable.Range(0, 100).Select(i => 0.6f + (0.003f * i)).ToArray();

        var scale = LoudnessScale.FitTo(levels);

        Assert.True(scale.GetHeight(levels[^1]) - scale.GetHeight(levels[0]) > 0.4);
    }

    [Fact]
    public void Heights_RiseWithTheLevel_AndStayBetweenNothingAndFull()
    {
        var scale = LoudnessScale.FitTo(Enumerable.Range(1, 100).Select(i => i / 100f).ToArray());

        var heights = Enumerable.Range(0, 200).Select(i => scale.GetHeight(i / 100.0)).ToArray();

        Assert.Equal(heights.Order(), heights);
        Assert.Equal(0, heights[0]);
        Assert.Equal(1, heights[^1]);
    }

    [Fact]
    public void Silence_HasNoHeight() => Assert.Equal(0, LoudnessScale.FitTo([0f, 0f]).GetHeight(0));
}
