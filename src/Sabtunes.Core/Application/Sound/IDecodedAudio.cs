namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// The sound of one file, read as stereo samples, from its start unless told otherwise.
/// </summary>
public interface IDecodedAudio : IDisposable
{
    /// <summary>Gets the number of samples per second of each channel.</summary>
    int SampleRate { get; }

    /// <summary>Gets the length the file claims to have.</summary>
    TimeSpan Length { get; }

    /// <summary>Gets a value indicating whether reading or going to a place failed because of an error.</summary>
    bool HasFailed { get; }

    /// <summary>Goes to another place in the file, where reading goes on.</summary>
    /// <param name="position">The place.</param>
    /// <returns><see langword="false"/> if that is not possible.</returns>
    bool TrySeek(TimeSpan position);

    /// <summary>Reads the next samples.</summary>
    /// <param name="stereo">Filled with left and right samples in turn. Mono sound is on both.</param>
    /// <returns>How many values were filled in; 0 at the end.</returns>
    int Read(Span<float> stereo);
}
