namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Writes sound files whose every sample is known.
/// </summary>
internal static class WavFile
{
    private const int ChannelCount = 2;
    private const int BitsPerSample = 24;
    private const int BytesPerFrame = ChannelCount * BitsPerSample / 8;

    /// <summary>Writes a stereo file with 24 bits, the same in both channels.</summary>
    /// <param name="path">The new file.</param>
    /// <param name="sampleRate">The samples per second.</param>
    /// <param name="samples">The samples, as whole numbers of 24 bits.</param>
    /// <returns>The path.</returns>
    public static string Write(string path, int sampleRate, IReadOnlyCollection<int> samples)
    {
        var dataBytes = samples.Count * BytesPerFrame;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)ChannelCount);
        writer.Write(sampleRate);
        writer.Write(sampleRate * BytesPerFrame);
        writer.Write((short)BytesPerFrame);
        writer.Write((short)BitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples)
        {
            for (var channel = 0; channel < ChannelCount; channel++)
            {
                writer.Write((byte)sample);
                writer.Write((byte)(sample >> 8));
                writer.Write((byte)(sample >> 16));
            }
        }

        return path;
    }
}
