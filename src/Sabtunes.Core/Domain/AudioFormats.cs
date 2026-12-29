namespace Sabtunes.Core.Domain;

/// <summary>
/// The format of a song, the formats of an album's songs, or the formats to look for.
/// </summary>
/// <remarks>The numbers are stored in the database and the settings, the names in the rules of auto-playlists: never change either.</remarks>
[Flags]
public enum AudioFormats
{
    /// <summary>Not known; as something to look for, any format.</summary>
    None = 0,

    /// <summary>FLAC with 24 bits or more for each sample.</summary>
    Flac24 = 1 << 0,

    /// <summary>FLAC with fewer bits, usually 16 as on a CD.</summary>
    Flac16 = 1 << 1,

    /// <summary>Apple Lossless.</summary>
    Alac = 1 << 2,

    /// <summary>WAV with uncompressed sound.</summary>
    Wav = 1 << 3,

    /// <summary>AIFF.</summary>
    Aiff = 1 << 4,

    /// <summary>DSD, the format of Super Audio CDs.</summary>
    Dsd = 1 << 5,

    /// <summary>Monkey's Audio.</summary>
    Ape = 1 << 6,

    /// <summary>WavPack.</summary>
    WavPack = 1 << 7,

    /// <summary>Windows Media Audio Lossless.</summary>
    WmaLossless = 1 << 8,

    /// <summary>MP3.</summary>
    Mp3 = 1 << 9,

    /// <summary>AAC.</summary>
    Aac = 1 << 10,

    /// <summary>Ogg Vorbis.</summary>
    Vorbis = 1 << 11,

    /// <summary>Opus.</summary>
    Opus = 1 << 12,

    /// <summary>Windows Media Audio.</summary>
    Wma = 1 << 13,

    /// <summary>FLAC with any number of bits.</summary>
    Flac = Flac24 | Flac16,

    /// <summary>Every format that keeps the sound as it was.</summary>
    Lossless = Flac | Alac | Wav | Aiff | Dsd | Ape | WavPack | WmaLossless,

    /// <summary>Every format that leaves out part of the sound.</summary>
    Lossy = Mp3 | Aac | Vorbis | Opus | Wma,
}
