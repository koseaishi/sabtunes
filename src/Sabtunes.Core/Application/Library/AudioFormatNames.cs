using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// What audio formats are called, and the order they are listed in.
/// </summary>
public static class AudioFormatNames
{
    // Lossless ones first. FLAC stands for the one with 16 bits when it is a song's or an album's.
    private static readonly (AudioFormats Format, string English)[] Names =
    [
        (AudioFormats.Flac24, "FLAC 24-bit"),
        (AudioFormats.Flac, "FLAC"),
        (AudioFormats.Alac, "ALAC"),
        (AudioFormats.Wav, "WAV"),
        (AudioFormats.Aiff, "AIFF"),
        (AudioFormats.Dsd, "DSD"),
        (AudioFormats.Ape, "APE"),
        (AudioFormats.WavPack, "WavPack"),
        (AudioFormats.WmaLossless, "WMA Lossless"),
        (AudioFormats.Mp3, "MP3"),
        (AudioFormats.Aac, "AAC"),
        (AudioFormats.Vorbis, "Ogg Vorbis"),
        (AudioFormats.Opus, "Opus"),
        (AudioFormats.Wma, "WMA"),
    ];

    /// <summary>Gets every single format with its name in English, in order.</summary>
    public static IReadOnlyList<(AudioFormats Format, string English)> All => Names;

    /// <summary>Gets what the format of a song, or of all songs of an album, is called.</summary>
    /// <param name="formats">The format, or several.</param>
    /// <returns>The name to show.</returns>
    public static string Of(AudioFormats formats)
    {
        if (formats == AudioFormats.None)
        {
            return Phrase.Of("Unknown format");
        }

        var index = IndexOf(formats);
        return index < 0 ? Phrase.Of("Several formats") : Phrase.Of(Names[index].English);
    }

    /// <summary>Gets the place of a song or an album when sorted by format: several formats come after the single ones,
    /// and unknown ones last.</summary>
    /// <param name="formats">The format, or several.</param>
    /// <returns>A number that is the same for all that have the same name.</returns>
    public static int RankOf(AudioFormats formats)
    {
        if (formats == AudioFormats.None)
        {
            return int.MaxValue;
        }

        var index = IndexOf(formats);
        return index < 0 ? Names.Length : index;
    }

    private static int IndexOf(AudioFormats formats)
    {
        var listed = formats == AudioFormats.Flac16 ? AudioFormats.Flac : formats;
        return Array.FindIndex(Names, name => name.Format == listed);
    }
}
