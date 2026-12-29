using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Infrastructure.Audio;
using Sabtunes.Infrastructure.Audio.Output;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// Opens BASS's silent device for shared output, where playback still advances, and a <see cref="CapturingDevice"/> for the rest.
/// </summary>
internal sealed class TestOutputFactory : IAudioOutputFactory
{
    /// <summary>The Windows id of the silent device.</summary>
    public const string SilentId = "silent";

    /// <summary>Gets the rates that the capturing device takes.</summary>
    public HashSet<int> SupportedRates { get; } = [44100, 48000, 96000];

    public List<CapturingDevice> Devices { get; } = [];

    public OutputProblem? Problem { get; set; }

    public bool TryOpen(
        OutputChoice choice,
        int sampleRate,
        [NotNullWhen(true)] out IAudioOutput? output,
        [NotNullWhen(false)] out OutputProblem? problem)
    {
        problem = Problem;
        output = problem is not null ? null : choice.Kind == OutputKind.Shared ? OpenSilent(choice) : OpenCapturing(choice, sampleRate);
        return output is not null;
    }

    public void ReleaseDriver()
    {
    }

    private static SharedOutput? OpenSilent(OutputChoice choice) =>
        SharedOutput.TryOpen(
            choice, new WindowsDevice(BassRuntime.NoSoundDevice, SilentId, "Silent", IsDefault: true), BassRuntime.NoSoundDevice, NullLogger.Instance, out _);

    private PulledOutput OpenCapturing(OutputChoice choice, int sampleRate)
    {
        int? ChooseRate(int wanted) => SampleRates.Choose(wanted, SupportedRates.Contains);
        var rate = ChooseRate(sampleRate)!.Value;
        var mixer = PulledOutput.CreateMixer(rate);
        var device = new CapturingDevice(mixer, rate);
        Devices.Add(device);
        return new PulledOutput(choice, device, mixer, ChooseRate, NullLogger.Instance);
    }
}
