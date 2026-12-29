namespace Sabtunes.Plugins.Converter;

/// <summary>
/// How a song came out.
/// </summary>
internal enum ConversionOutcome
{
    Converted,

    /// <summary>The cover inside the song could not be read; the music is there.</summary>
    ConvertedWithoutCover,

    /// <summary>FFmpeg wrote a file but stumbled over parts of the song.</summary>
    ConvertedFromDamaged,

    /// <summary>Converting would have made it no better, so it is the same file.</summary>
    Copied,

    /// <summary>A file of that name was there before and was left alone.</summary>
    AlreadyThere,
}
