namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// The formats of the playing track and of what is sent to the device.
/// </summary>
public sealed record SignalPath
{
    private const int OutputChannels = 2;

    /// <summary>Gets the track's samples per second.</summary>
    public required int SourceSampleRate { get; init; }

    /// <summary>Gets the track's bits per sample, or 0 for a lossy format, which has none.</summary>
    public required int SourceBits { get; init; }

    /// <summary>Gets the track's channels.</summary>
    public required int SourceChannels { get; init; }

    /// <summary>Gets the way to the device.</summary>
    public required OutputKind Kind { get; init; }

    /// <summary>Gets the samples per second the device gets.</summary>
    public required int OutputSampleRate { get; init; }

    /// <summary>Gets the bits per sample the device gets, or 0 when unknown.</summary>
    public required int OutputBits { get; init; }

    /// <summary>Gets the gain that evens out loudness, in dB.</summary>
    public required double GainDb { get; init; }

    /// <summary>Finds what makes the sound differ from the one in the file.</summary>
    /// <param name="volume">The volume in Sabtunes, from 0 to 1.</param>
    /// <returns>The changes; empty when every sample arrives as it is.</returns>
    public IReadOnlyList<SignalChange> GetChanges(double volume)
    {
        var changes = new List<SignalChange>();
        void AddIf(bool applies, SignalChange change)
        {
            if (applies)
            {
                changes.Add(change);
            }
        }

        AddIf(SourceSampleRate != OutputSampleRate, SignalChange.Resampled);
        AddIf(SourceChannels > OutputChannels, SignalChange.MixedDown);
        AddIf(OutputBits > 0 && SourceBits > OutputBits, SignalChange.FewerBits);
        AddIf(GainDb != 0, SignalChange.ReplayGain);
        AddIf(volume < 1, SignalChange.Volume);
        AddIf(Kind == OutputKind.Shared, SignalChange.WindowsMixer);
        return changes;
    }
}
