using Sabtunes.Infrastructure.Audio.Output;

namespace Sabtunes.Tests.Infrastructure;

public sealed class SampleRatesTests
{
    [Theory]
    [InlineData(44100, "44100,48000,96000", 44100)]
    [InlineData(44100, "48000,88200,96000", 88200)]
    [InlineData(44100, "48000", 48000)]
    [InlineData(192000, "44100,48000,96000", 96000)]
    [InlineData(22050, "44100,48000", 44100)]
    [InlineData(11025, "48000", 48000)]
    public void Choose_TakesTheRateThatLosesLeast(int wanted, string supported, int expected)
    {
        var rates = supported.Split(',').Select(int.Parse).ToHashSet();

        Assert.Equal(expected, SampleRates.Choose(wanted, rates.Contains));
    }

    [Fact]
    public void Choose_NothingSupported_IsNull() => Assert.Null(SampleRates.Choose(44100, _ => false));
}
