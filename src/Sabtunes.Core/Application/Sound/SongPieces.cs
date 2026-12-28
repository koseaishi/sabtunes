namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Two short pieces of a song in mono, which stand for all of it: reading all of a library would take days.
/// </summary>
/// <param name="SampleRate">The samples per second.</param>
/// <param name="Samples">The samples of each piece.</param>
internal sealed record SongPieces(int SampleRate, IReadOnlyList<float[]> Samples)
{
    private const int ChannelCount = 2;
    private const int PieceSeconds = 15;

    // Not the start and the end, which are often quieter than the rest.
    private static readonly double[] Positions = [0.25, 0.6];

    /// <summary>Reads the pieces.</summary>
    /// <param name="audio">The song's sound.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The pieces, or <see langword="null"/> when the song cannot be read.</returns>
    public static SongPieces? TryRead(IDecodedAudio audio, CancellationToken cancellationToken)
    {
        var samples = new List<float[]>();
        var stereo = new float[audio.SampleRate * PieceSeconds * ChannelCount];
        foreach (var position in Positions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = audio.Length * position;

            // A song too short for this is read from its start.
            if (start + TimeSpan.FromSeconds(PieceSeconds) <= audio.Length && !audio.TrySeek(start))
            {
                return null;
            }

            samples.Add(ToMono(stereo.AsSpan(0, ReadFully(audio, stereo))));
        }

        return audio.HasFailed ? null : new SongPieces(audio.SampleRate, samples);
    }

    private static int ReadFully(IDecodedAudio audio, float[] stereo)
    {
        var count = 0;
        while (count < stereo.Length && audio.Read(stereo.AsSpan(count)) is > 0 and var read)
        {
            count += read;
        }

        return count;
    }

    private static float[] ToMono(ReadOnlySpan<float> stereo)
    {
        var mono = new float[stereo.Length / ChannelCount];
        for (var i = 0; i < mono.Length; i++)
        {
            mono[i] = (stereo[i * ChannelCount] + stereo[(i * ChannelCount) + 1]) / ChannelCount;
        }

        return mono;
    }
}
