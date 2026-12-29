namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What decides how a file is converted.
/// </summary>
internal sealed record SongFacts
{
    private static readonly HashSet<string> LosslessCodecs = new(StringComparer.Ordinal)
    {
        "flac", "alac", "ape", "wavpack", "tta", "tak", "wmalossless", "mp4als", "shorten", "mlp", "truehd", "dst",
    };

    /// <summary>Gets FFmpeg's name of the codec, such as <c>flac</c> or <c>pcm_s16le</c>.</summary>
    public required string Codec { get; init; }

    public required int SampleRate { get; init; }

    /// <summary>Gets the bits per sample; 0 when the codec has none, as the lossy ones.</summary>
    public int BitDepth { get; init; }

    public bool HasCover { get; init; }

    /// <summary>Gets whether it is a video, not only a song with a cover.</summary>
    public bool HasVideo { get; init; }

    public bool IsLossless => LosslessCodecs.Contains(Codec)
        || Codec.StartsWith("pcm_", StringComparison.Ordinal)
        || Codec.StartsWith("dsd_", StringComparison.Ordinal);
}
