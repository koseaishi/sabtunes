using Sabtunes.Core.Domain;
using TagLib;
using TagLib.Mpeg4;
using TagLib.Riff;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Tells the format of an opened file by what is in it: an .m4a file can be lossy or lossless.
/// </summary>
internal static class AudioFormatReader
{
    private const int HighBitDepth = 24;

    // Format tags of Microsoft's mmreg.h.
    private const ushort PcmTag = 0x0001;
    private const ushort FloatTag = 0x0003;
    private const ushort VoiceWmaTag = 0x000A;
    private const ushort Mp3Tag = 0x0055;
    private const ushort FirstWmaTag = 0x0160;
    private const ushort LastWmaTag = 0x0162;
    private const ushort LosslessWmaTag = 0x0163;
    private const ushort ExtensibleTag = 0xFFFE;

    public static AudioFormats Read(TagLib.File file) =>
        file.Properties?.Codecs.OfType<IAudioCodec>().Select(FormatOf).FirstOrDefault() ?? AudioFormats.None;

    private static AudioFormats FormatOf(IAudioCodec codec) => codec switch
    {
        TagLib.Flac.StreamHeader flac => FlacWith(flac.BitsPerSample),
        TagLib.Mpeg.AudioHeader => AudioFormats.Mp3,
        TagLib.Aac.AudioHeader => AudioFormats.Aac,
        TagLib.Ogg.Codecs.Vorbis => AudioFormats.Vorbis,
        TagLib.Ogg.Codecs.Opus => AudioFormats.Opus,
        TagLib.Aiff.StreamHeader => AudioFormats.Aiff,
        TagLib.Ape.StreamHeader => AudioFormats.Ape,
        TagLib.WavPack.StreamHeader => AudioFormats.WavPack,
        TagLib.Dsf.StreamHeader => AudioFormats.Dsd,
        IsoAudioSampleEntry entry => FormatOf(entry),
        WaveFormatEx wave => FormatOf(wave.FormatTag),
        _ => AudioFormats.None,
    };

    // "drms" is AAC with copy protection.
    private static AudioFormats FormatOf(IsoAudioSampleEntry entry) => entry.BoxType.ToString() switch
    {
        "alac" => AudioFormats.Alac,
        "mp4a" or "drms" => AudioFormats.Aac,
        "fLaC" => FlacWith(entry.AudioSampleSize),
        _ => AudioFormats.None,
    };

    private static AudioFormats FormatOf(ushort waveTag) => waveTag switch
    {
        PcmTag or FloatTag or ExtensibleTag => AudioFormats.Wav,
        Mp3Tag => AudioFormats.Mp3,
        VoiceWmaTag or (>= FirstWmaTag and <= LastWmaTag) => AudioFormats.Wma,
        LosslessWmaTag => AudioFormats.WmaLossless,
        _ => AudioFormats.None,
    };

    private static AudioFormats FlacWith(int bits) => bits >= HighBitDepth ? AudioFormats.Flac24 : AudioFormats.Flac16;
}
