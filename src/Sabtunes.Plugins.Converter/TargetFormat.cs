namespace Sabtunes.Plugins.Converter;

/// <summary>
/// One of the formats songs can be converted to.
/// </summary>
internal sealed record TargetFormat
{
    /// <summary>What a CD has, and "normal" FLAC files.</summary>
    public const int NormalBitDepth = 16;

    /// <summary>The most that MP3 allows, and more than anyone hears.</summary>
    public const int HighestSampleRate = 48_000;

    /// <summary>Gets all formats, the default first.</summary>
    public static IReadOnlyList<TargetFormat> All { get; } =
    [
        new()
        {
            Id = "mp3-320",
            EnglishName = "MP3, 320 kbps",
            EnglishDescription = "Plays everywhere, in the best quality MP3 has. Songs that are MP3 already are copied as they are.",
            Codec = "mp3",
            Extensions = [".mp3"],
            Muxer = "mp3",
            EncoderArguments = ["-c:a", "libmp3lame", "-b:a", "320k", "-id3v2_version", "3"],
        },
        new()
        {
            Id = "mp3-192",
            EnglishName = "MP3, 192 kbps",
            EnglishDescription = "Plays everywhere and takes little space. Songs that are MP3 already are copied as they are.",
            Codec = "mp3",
            Extensions = [".mp3"],
            Muxer = "mp3",
            EncoderArguments = ["-c:a", "libmp3lame", "-b:a", "192k", "-id3v2_version", "3"],
        },
        new()
        {
            Id = "flac-16",
            EnglishName = "FLAC, 16-bit",
            EnglishDescription = "Turns 24-bit songs into normal FLAC: 16-bit, 44.1 or 48 kHz. Normal FLAC and lossy songs such as MP3 are copied as they are, since FLAC cannot make them better.",
            Codec = "flac",
            Extensions = [".flac"],
            Muxer = "flac",
            EncoderArguments = ["-c:a", "flac", "-compression_level", "8"],
        },
        new()
        {
            Id = "aac-256",
            EnglishName = "AAC, 256 kbps",
            EnglishDescription = "M4A files, as Apple devices like them. Songs that are AAC already are copied as they are.",
            Codec = "aac",
            Extensions = [".m4a", ".m4b", ".mp4", ".aac"],
            Muxer = "ipod",
            EncoderArguments = ["-c:a", "aac", "-b:a", "256k"],
        },
    ];

    /// <summary>Gets the name it is saved by in the settings.</summary>
    public required string Id { get; init; }

    public required string EnglishName { get; init; }

    public required string EnglishDescription { get; init; }

    public string Name => ConverterPhrase.Of(EnglishName);

    public string Description => ConverterPhrase.Of(EnglishDescription);

    /// <summary>Gets FFmpeg's name of the codec.</summary>
    public required string Codec { get; init; }

    /// <summary>Gets the extensions such files have, the one for new files first.</summary>
    public required IReadOnlyList<string> Extensions { get; init; }

    public string Extension => Extensions[0];

    /// <summary>Gets FFmpeg's name of the file format; the extension does not say it while a file is being written.</summary>
    public required string Muxer { get; init; }

    public required IReadOnlyList<string> EncoderArguments { get; init; }

    public bool IsLossless => Codec == "flac";

    /// <summary>Gets whether converting a song would only lose quality or space.</summary>
    /// <param name="song">What the song is.</param>
    /// <param name="path">Its file.</param>
    /// <returns><see langword="true"/> when the file is better copied.</returns>
    public bool IsFineAsItIs(SongFacts song, string path)
    {
        if (song.HasVideo)
        {
            return false;
        }

        // The codec alone is not enough: MP3 inside an .mka file does not play everywhere.
        var isThisFormat = song.Codec == Codec && Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        return IsLossless
            ? !song.IsLossless || (isThisFormat && IsNormal(song))
            : isThisFormat;
    }

    private static bool IsNormal(SongFacts song) =>
        song.BitDepth is > 0 and <= NormalBitDepth && song.SampleRate <= HighestSampleRate;
}
