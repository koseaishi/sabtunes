using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.Core;

public sealed class SignalPathTests
{
    private static readonly SignalPath Untouched = new()
    {
        SourceSampleRate = 96000,
        SourceBits = 24,
        SourceChannels = 2,
        Kind = OutputKind.Exclusive,
        OutputSampleRate = 96000,
        OutputBits = 24,
        GainDb = 0,
    };

    [Fact]
    public void GetChanges_SameFormatAtFullVolume_IsEmpty()
    {
        Assert.Empty(Untouched.GetChanges(volume: 1));
        Assert.Empty((Untouched with { SourceBits = 16, OutputBits = 32, SourceChannels = 1 }).GetChanges(volume: 1));
    }

    [Fact]
    public void GetChanges_NamesEverythingThatChangesSamples()
    {
        var signal = Untouched with { SourceChannels = 6, OutputSampleRate = 48000, OutputBits = 16, GainDb = -6, Kind = OutputKind.Shared };

        Assert.Equal(Enum.GetValues<SignalChange>(), signal.GetChanges(volume: 0.5));
    }

    [Fact]
    public void GetChanges_LossyOrUnknownBits_AreNotCalledShortened()
    {
        Assert.Empty((Untouched with { SourceBits = 0, OutputBits = 16 }).GetChanges(volume: 1));
        Assert.Empty((Untouched with { OutputBits = 0 }).GetChanges(volume: 1));
    }
}
