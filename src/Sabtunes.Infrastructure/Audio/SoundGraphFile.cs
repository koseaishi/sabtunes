using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Writes and reads a <see cref="SoundGraph"/> as a small file.
/// </summary>
/// <remarks>
/// The frequencies are stored as grey JPEGs, one line for each moment: about a tenth of their size, and what gets lost
/// cannot be seen. Packing them without loss hardly makes them smaller. The loudness is tiny and packed without loss.
/// </remarks>
internal static class SoundGraphFile
{
    // Raise it when songs are measured or stored differently, so old files are not used again.
    private const int FormatVersion = 1;

    private const int JpegQuality = 35;
    private const double Dpi = 96;

    /// <summary>Writes a graph.</summary>
    /// <param name="stream">Where to.</param>
    /// <param name="stamp">The version of the file that was measured.</param>
    /// <param name="graph">The graph.</param>
    public static void Write(Stream stream, FileStamp stamp, SoundGraph graph)
    {
        using var writer = new BinaryWriter(stream);
        writer.Write(FormatVersion);
        writer.Write(stamp.SizeBytes);
        writer.Write(stamp.ModifiedUtc.Ticks);
        writer.Write(graph.Spectrum.SampleRate);
        writer.Write(graph.Spectrum.ColumnsPerSecond);
        writer.Write(graph.Waveform.SliceCount);
        WriteBlock(writer, PackWaveform(graph.Waveform));
        WriteBlock(writer, PackPicture(graph.Spectrum.Musical));
        WriteBlock(writer, PackPicture(graph.Spectrum.Technical));
    }

    /// <summary>Reads a graph.</summary>
    /// <param name="stream">Where from.</param>
    /// <param name="stamp">The version of the file it has to be of.</param>
    /// <returns>The graph, or <see langword="null"/> when it is of another version.</returns>
    public static SoundGraph? Read(Stream stream, FileStamp stamp)
    {
        using var reader = new BinaryReader(stream);
        if (!IsOf(reader, stamp))
        {
            return null;
        }

        var sampleRate = reader.ReadInt32();
        var columnsPerSecond = reader.ReadDouble();
        var waveform = UnpackWaveform(reader.ReadInt32(), ReadBlock(reader));
        var musical = UnpackPicture(ReadBlock(reader), MusicalScale.RowCount);
        var technical = UnpackPicture(ReadBlock(reader), AudioSpectrum.TechnicalRowCount);
        return new SoundGraph(waveform, AudioSpectrum.Create(sampleRate, columnsPerSecond, musical, technical));
    }

    /// <summary>Tells whether a graph is of a version of a file, without reading all of it.</summary>
    /// <param name="stream">Where from.</param>
    /// <param name="stamp">The version.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public static bool IsOf(Stream stream, FileStamp stamp)
    {
        using var reader = new BinaryReader(stream);
        return IsOf(reader, stamp);
    }

    private static bool IsOf(BinaryReader reader, FileStamp stamp) =>
        reader.ReadInt32() == FormatVersion
        && reader.ReadInt64() == stamp.SizeBytes
        && reader.ReadInt64() == stamp.ModifiedUtc.Ticks;

    private static void WriteBlock(BinaryWriter writer, byte[] block)
    {
        writer.Write(block.Length);
        writer.Write(block);
    }

    private static byte[] ReadBlock(BinaryReader reader)
    {
        var length = reader.ReadInt32();
        if (length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position)
        {
            throw new InvalidDataException("The file is damaged.");
        }

        return reader.ReadBytes(length);
    }

    private static byte[] PackWaveform(Waveform waveform)
    {
        using var packed = new MemoryStream();
        using (var brotli = new BrotliStream(packed, CompressionLevel.Optimal))
        {
            foreach (var channel in Enum.GetValues<SoundChannel>())
            {
                brotli.Write(waveform.GetPackedLevels(channel));
            }
        }

        return packed.ToArray();
    }

    private static Waveform UnpackWaveform(int sliceCount, byte[] packed)
    {
        if (sliceCount is <= 0 or > Waveform.MostSlices)
        {
            throw new InvalidDataException("The file is damaged.");
        }

        using var brotli = new BrotliStream(new MemoryStream(packed), CompressionMode.Decompress);
        var levels = Enumerable.Range(0, Waveform.ChannelCount).Select(_ => new byte[sliceCount]).ToArray();
        foreach (var channel in levels)
        {
            brotli.ReadExactly(channel);
        }

        return new Waveform(levels);
    }

    private static byte[] PackPicture(SpectrumPicture picture)
    {
        var height = picture.Detail.Length / picture.RowCount;
        var image = BitmapSource.Create(
            picture.RowCount, height, Dpi, Dpi, PixelFormats.Gray8, null, picture.Detail.ToArray(), picture.RowCount);
        var encoder = new JpegBitmapEncoder { QualityLevel = JpegQuality };
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var packed = new MemoryStream();
        encoder.Save(packed);
        return packed.ToArray();
    }

    private static byte[] UnpackPicture(byte[] packed, int rowCount)
    {
        using var stream = new MemoryStream(packed);
        var decoder = new JpegBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var image = decoder.Frames[0];
        if (image.PixelWidth != rowCount || image.Format != PixelFormats.Gray8)
        {
            throw new InvalidDataException("The file is damaged.");
        }

        var strengths = new byte[rowCount * image.PixelHeight];
        image.CopyPixels(strengths, rowCount, 0);
        return strengths;
    }
}
