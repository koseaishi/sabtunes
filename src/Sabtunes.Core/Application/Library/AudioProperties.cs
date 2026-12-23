namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Technical details of an audio file's stream.
/// </summary>
public sealed record AudioProperties
{
    /// <summary>Gets the codec as the file describes it, e.g. "Flac Audio" or "MPEG Version 1 Audio, Layer 3".</summary>
    public required string Codec { get; init; }

    /// <summary>Gets the average bitrate in kbit/s, or 0 when unknown.</summary>
    public required int BitrateKbps { get; init; }

    /// <summary>Gets the sample rate in Hz, or 0 when unknown.</summary>
    public required int SampleRateHz { get; init; }

    /// <summary>Gets the bits per sample, or 0 for lossy formats that have none.</summary>
    public required int BitsPerSample { get; init; }

    /// <summary>Gets the number of channels, or 0 when unknown.</summary>
    public required int Channels { get; init; }
}
