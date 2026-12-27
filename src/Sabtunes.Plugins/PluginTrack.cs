namespace Sabtunes.Plugins;

/// <summary>
/// One song in the library, as plugins see it.
/// </summary>
public sealed record PluginTrack
{
    /// <summary>Gets the full file path.</summary>
    public required string Path { get; init; }

    /// <summary>Gets the title.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the artist.</summary>
    public required string Artist { get; init; }

    /// <summary>Gets the album artist.</summary>
    public required string AlbumArtist { get; init; }

    /// <summary>Gets the album title.</summary>
    public required string Album { get; init; }

    /// <summary>Gets the disc number, or 0 when unknown.</summary>
    public required int DiscNumber { get; init; }

    /// <summary>Gets the track number, or 0 when unknown.</summary>
    public required int TrackNumber { get; init; }

    /// <summary>Gets the release year, or 0 when unknown.</summary>
    public required int Year { get; init; }

    /// <summary>Gets the duration.</summary>
    public required TimeSpan Duration { get; init; }
}
