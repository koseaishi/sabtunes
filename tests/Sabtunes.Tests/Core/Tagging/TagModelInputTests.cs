using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Tests.Core.Tagging;

public sealed class TagModelInputTests
{
    private const double Seconds = 5;

    // The bands of moment 50 of the sound in the test below, calculated from Essentia's recipe without any code of the app.
    private static readonly float[] Expected =
    [
        0.03f, 2.66f, 3.32f, 2.79f, 1.11f, 0.01f, 0.17f, 2.53f, 3.30f, 2.90f, 1.59f, 0.14f,
        0.34f, 2.40f, 3.27f, 2.99f, 1.88f, 0.17f, 0.33f, 2.23f, 3.24f, 3.06f, 2.10f, 0.39f,
        0.31f, 2.05f, 3.20f, 3.11f, 2.28f, 0.77f, 0.50f, 1.88f, 3.14f, 3.14f, 1.97f, 0.29f,
        1.37f, 2.92f, 3.16f, 2.26f, 0.20f, 2.34f, 3.12f, 2.77f, 1.10f, 2.36f, 3.10f, 2.60f,
        0.52f, 2.89f, 2.95f, 1.45f, 2.72f, 2.99f, 1.58f, 2.83f, 2.86f, 1.82f, 3.00f, 2.34f,
        2.76f, 2.79f, 2.47f, 2.90f, 2.35f, 2.91f, 2.39f, 2.88f, 2.56f, 2.75f, 2.76f, 2.56f,
        2.85f, 2.62f, 2.67f, 2.82f, 2.66f, 2.66f, 2.75f, 2.76f, 2.69f, 2.70f, 2.71f, 2.71f,
        2.72f, 2.72f, 2.71f, 2.72f, 2.72f, 2.72f, 2.71f, 2.71f, 2.70f, 2.71f, 2.75f, 2.51f,
    ];

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    [InlineData(11025)]
    public void Downsampler_KeepsLowTones(int sampleRate)
    {
        var expected = Tone(1000, Downsampler.TargetRate);

        var actual = new Downsampler(sampleRate).Convert(Tone(1000, sampleRate));

        Assert.Equal(expected.Length, actual.Length);
        Assert.All(Enumerable.Range(100, expected.Length - 200), i => Assert.Equal(expected[i], actual[i], 0.01f));
    }

    // Without a filter this tone would come back as one of 4000 Hz.
    [Fact]
    public void Downsampler_RemovesTonesItCannotHold() =>
        Assert.All(new Downsampler(48000).Convert(Tone(12000, 48000)).Skip(100).SkipLast(100), sample => Assert.Equal(0, sample, 0.01f));

    // The expected numbers follow from the model's recipe: the band around 1000 Hz (15 mel), and
    // log10(1 + 10000 * power * weight) for a tone at full scale.
    [Fact]
    public void CreatePatches_ToneIsInItsBandAtTheRightStrength()
    {
        var patches = new TagModelInput().CreatePatches(Tone(1000, 44100), 44100);

        Assert.Equal(0, patches.Length % (TagModelInput.PatchLength * TagModelInput.BandCount));
        Assert.Equal(2, patches.Length / (TagModelInput.PatchLength * TagModelInput.BandCount));
        var moment = patches.AsSpan(50 * TagModelInput.BandCount, TagModelInput.BandCount).ToArray();
        Assert.InRange(Array.IndexOf(moment, moment.Max()), 30, 33);
        Assert.InRange(moment.Max(), 6, 7);
        Assert.InRange(moment[90], 0, 1);
    }

    [Fact]
    public void CreatePatches_AllBandsAreAsTheModelExpects()
    {
        var mono = Enumerable.Range(0, (int)(Seconds * 48000))
            .Select(i => (float)Enumerable.Range(0, 41).Sum(tone => 0.02 * Math.Sin((2 * Math.PI * (95 + (190 * tone)) * i / 48000) + (tone * tone))))
            .ToArray();

        var patches = new TagModelInput().CreatePatches(mono, 48000);

        var moment = patches.AsSpan(50 * TagModelInput.BandCount, TagModelInput.BandCount).ToArray();
        Assert.All(Expected.Zip(moment), pair => Assert.Equal(pair.First, pair.Second, 0.05f));
    }

    [Fact]
    public void CreatePatches_TooShort_GivesNone() => Assert.Empty(new TagModelInput().CreatePatches(new float[1000], 44100));

    private static float[] Tone(double frequency, int sampleRate) => Enumerable.Range(0, (int)(Seconds * sampleRate))
        .Select(i => (float)Math.Sin(2 * Math.PI * frequency * i / sampleRate))
        .ToArray();
}
