namespace Sabtunes.Core.Domain;

/// <summary>
/// One audio file in the library with the tag values Sabtunes uses.
/// </summary>
public sealed record Track
{
    /// <summary>Gets the full normalized file path.</summary>
    public required string Path { get; init; }

    /// <summary>Gets the file size in bytes when it was scanned.</summary>
    public required long SizeBytes { get; init; }

    /// <summary>Gets the file's last write time (UTC) when it was scanned.</summary>
    public required DateTime ModifiedUtc { get; init; }

    /// <summary>Gets the track title.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the track artist.</summary>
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

    /// <summary>Gets the genre text.</summary>
    public required string Genre { get; init; }

    /// <summary>Gets the duration.</summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>Gets the file's format, or <see cref="AudioFormats.None"/> when unknown.</summary>
    public AudioFormats Format { get; init; }

    /// <summary>Gets the ReplayGain track gain in dB, when tagged.</summary>
    public double? ReplayGainTrackDb { get; init; }

    /// <summary>Gets the ReplayGain album gain in dB, when tagged.</summary>
    public double? ReplayGainAlbumDb { get; init; }

    /// <summary>Gets how the artist's name is read, in kana, when it starts with a kanji and the library knows it.</summary>
    public string? ArtistReading { get; init; }

    /// <summary>Gets the key of the album this track belongs to.</summary>
    public string AlbumKey => AlbumKeys.Create(AlbumArtist, Album);
}
