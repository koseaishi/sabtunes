using System.Globalization;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Says where the sound goes, what happens to it on the way, and what keeps it from getting there.
/// </summary>
internal static class SignalText
{
    private const double HertzPerKilohertz = 1000;
    private const string Separator = " · ";

    /// <summary>Describes the way from the file to the device, such as "FLAC 24/96 → WASAPI Exclusive 24/96".</summary>
    /// <param name="filePath">The playing file.</param>
    /// <param name="signal">The formats.</param>
    /// <returns>The line.</returns>
    public static string Describe(string filePath, SignalPath signal)
    {
        var codec = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
        return $"{codec} {DescribeFormat(signal.SourceBits, signal.SourceSampleRate)} → {DescribeOutput(signal)}";
    }

    /// <summary>Describes what the device gets, such as "WASAPI Exclusive 24/96".</summary>
    /// <param name="signal">The formats.</param>
    /// <returns>The text.</returns>
    public static string DescribeOutput(SignalPath signal) =>
        $"{NameOf(signal.Kind)} {DescribeFormat(signal.OutputBits, signal.OutputSampleRate)}";

    /// <summary>Lists what changes the sound on the way.</summary>
    /// <param name="signal">The formats.</param>
    /// <param name="volume">The volume that is applied, from 0 to 1.</param>
    /// <returns>The changes; empty when there are none.</returns>
    public static string DescribeChanges(SignalPath signal, double volume) =>
        string.Join(Separator, signal.GetChanges(volume).Select(change => Describe(change, signal)));

    // Not translated: people look for these names when they set up their sound.
    public static string NameOf(OutputKind kind) => kind switch
    {
        OutputKind.Exclusive => "WASAPI Exclusive",
        OutputKind.Asio => "ASIO",
        _ => "Windows",
    };

    /// <summary>Says why there is no sound.</summary>
    /// <param name="problem">The problem, if any.</param>
    /// <returns>The sentence; empty without a problem.</returns>
    public static string Describe(OutputProblem? problem) => problem?.Kind switch
    {
        null => "",
        OutputProblemKind.NotConnected when problem.DeviceName.Length == 0 => Phrase.Of("Windows has no device to play to."),
        OutputProblemKind.NotConnected => Phrase.With("{0} is not connected.", problem.DeviceName),
        OutputProblemKind.Removed => Phrase.With("{0} was removed, so the music paused.", problem.DeviceName),
        OutputProblemKind.Busy => Phrase.With("Another app is using {0}.", NameOf(problem)),
        OutputProblemKind.ExclusiveRefused =>
            Phrase.With("{0} does not allow exclusive use. It can be turned on in the Windows sound settings.", NameOf(problem)),
        OutputProblemKind.FormatRefused => Phrase.With("{0} takes none of the formats Sabtunes can send.", NameOf(problem)),
        _ => Phrase.With("{0} did not start.", NameOf(problem)),
    };

    private static string NameOf(OutputProblem problem) =>
        problem.DeviceName.Length > 0 ? problem.DeviceName : Phrase.Of("The device");

    // The way audio people write it: bits, then kilohertz.
    private static string DescribeFormat(int bits, int sampleRate) =>
        bits > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{bits}/{sampleRate / HertzPerKilohertz:0.###}")
            : DescribeRate(sampleRate);

    private static string DescribeRate(int sampleRate) =>
        string.Create(CultureInfo.InvariantCulture, $"{sampleRate / HertzPerKilohertz:0.###} kHz");

    private static string Describe(SignalChange change, SignalPath signal) => change switch
    {
        SignalChange.Resampled => Phrase.With("converted to {0}", DescribeRate(signal.OutputSampleRate)),
        SignalChange.MixedDown => Phrase.Of("mixed down to stereo"),
        SignalChange.FewerBits => Phrase.With("shortened to {0} bits", signal.OutputBits),
        SignalChange.ReplayGain => string.Create(CultureInfo.InvariantCulture, $"ReplayGain {signal.GainDb:0.0} dB"),
        SignalChange.Volume => Phrase.Of("volume"),
        _ => Phrase.Of("Windows mixer"),
    };
}
