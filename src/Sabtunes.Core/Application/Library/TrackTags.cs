using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Raw tag values as read from a file, before library rules are applied.
/// </summary>
public sealed record TrackTags
{
    /// <summary>Gets the title tag.</summary>
    public string Title { get; init; } = "";

    /// <summary>Gets the artist (performers) tag.</summary>
    public string Artist { get; init; } = "";

    /// <summary>Gets the album artist tag.</summary>
    public string AlbumArtist { get; init; } = "";

    /// <summary>Gets the album tag.</summary>
    public string Album { get; init; } = "";

    /// <summary>Gets the disc number, or 0.</summary>
    public int DiscNumber { get; init; }

    /// <summary>Gets the track number, or 0.</summary>
    public int TrackNumber { get; init; }

    /// <summary>Gets the year, or 0.</summary>
    public int Year { get; init; }

    /// <summary>Gets the genre tag.</summary>
    public string Genre { get; init; } = "";

    /// <summary>Gets the audio duration.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Gets the file's format, or <see cref="AudioFormats.None"/> when unknown.</summary>
    public AudioFormats Format { get; init; }

    /// <summary>Gets the ReplayGain track gain in dB, when tagged.</summary>
    public double? ReplayGainTrackDb { get; init; }

    /// <summary>Gets the ReplayGain album gain in dB, when tagged.</summary>
    public double? ReplayGainAlbumDb { get; init; }
}
