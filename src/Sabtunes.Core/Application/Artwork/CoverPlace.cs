namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Where an image lies relative to an album's tracks; nearer places win between equally good names.
/// </summary>
public enum CoverPlace
{
    /// <summary>The album's own folder (above any disc folders).</summary>
    AlbumFolder,

    /// <summary>A disc folder such as <c>CD1</c> or <c>Disc 2</c>.</summary>
    DiscFolder,

    /// <summary>A folder inside the album that holds images, such as <c>Scans</c> or <c>Artwork</c>.</summary>
    Subfolder,
}
