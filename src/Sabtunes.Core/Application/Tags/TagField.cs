namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// The tags that can be edited.
/// </summary>
public enum TagField
{
    /// <summary>The song's title.</summary>
    Title,

    /// <summary>The song's artists.</summary>
    Artist,

    /// <summary>The artist the whole album is filed under.</summary>
    AlbumArtist,

    /// <summary>The album's title.</summary>
    Album,

    /// <summary>The genres.</summary>
    Genre,

    /// <summary>The release year.</summary>
    Year,

    /// <summary>The song's number on its disc.</summary>
    TrackNumber,

    /// <summary>The disc's number in the album.</summary>
    DiscNumber,
}
