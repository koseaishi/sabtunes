namespace Sabtunes.Tests;

/// <summary>
/// Writes small, valid music files.
/// </summary>
internal static class SilentAudio
{
    private const int Mp3FrameBytes = 417;
    private const int Mp3FramesPerSecond = 38;
    private const int WavSampleRate = 44100;
    private const int WavHeaderBytes = 44;

    // MPEG 1 layer 3, 128 kbps, 44.1 kHz, stereo. A frame of zeros after the header decodes to silence.
    private static readonly byte[] Mp3FrameHeader = [0xFF, 0xFB, 0x90, 0x00];

    // 0.3 seconds of a plain tone as AAC, made with FFmpeg: an MP4 container is too much to build by hand.
    private const string TinyM4a =
        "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";

    public static string WriteM4a(string folder, string name)
    {
        var path = Path.Join(folder, name);
        File.WriteAllBytes(path, Convert.FromBase64String(TinyM4a));
        return path;
    }

    public static string WriteMp3(string folder, string name, int seconds)
    {
        var frame = new byte[Mp3FrameBytes];
        Mp3FrameHeader.CopyTo(frame, 0);
        var path = Path.Join(folder, name);
        File.WriteAllBytes(path, Enumerable.Repeat(frame, seconds * Mp3FramesPerSecond).SelectMany(bytes => bytes).ToArray());
        return path;
    }

    // 16-bit mono.
    public static string WriteWav(string folder, string name, int seconds)
    {
        var dataBytes = seconds * WavSampleRate * sizeof(short);
        var path = Path.Join(folder, name);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(WavHeaderBytes - 8 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(WavSampleRate);
        writer.Write(WavSampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);
        writer.Write(new byte[dataBytes]);
        return path;
    }
}
