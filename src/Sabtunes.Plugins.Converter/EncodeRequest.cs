namespace Sabtunes.Plugins.Converter;

/// <summary>
/// One file for FFmpeg to write.
/// </summary>
/// <param name="Source">The file to read.</param>
/// <param name="Destination">The file to write; replaced if it exists.</param>
/// <param name="Format">What to write.</param>
/// <param name="Facts">What the source is.</param>
/// <param name="Covers">Whether the cover comes along.</param>
internal sealed record EncodeRequest(
    string Source, string Destination, TargetFormat Format, SongFacts Facts, CoverHandling Covers = CoverHandling.Keep);
