namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What the window remembers for the next time.
/// </summary>
internal sealed record ConverterSettings
{
    /// <summary>Gets the <see cref="TargetFormat.Id"/> of the format.</summary>
    public string FormatId { get; init; } = "";

    /// <summary>Gets where converted songs go; empty for a folder in the user's Music folder.</summary>
    public string Destination { get; init; } = "";

    /// <summary>Gets the <c>ffmpeg.exe</c> the user picked, if any.</summary>
    public string? FfmpegPath { get; init; }
}
