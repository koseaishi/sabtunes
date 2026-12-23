namespace Sabtunes.Core.Application.Library;

/// <summary>
/// What the artwork pass needs to know about one album.
/// </summary>
/// <param name="AlbumId">The album's database id.</param>
/// <param name="AlbumKey">The album key.</param>
/// <param name="CoverTrackPath">The first track of the album (lowest disc and track number).</param>
/// <param name="SourceModifiedUtc">The newest modification time among the album's tracks.</param>
public sealed record AlbumArtworkSource(long AlbumId, string AlbumKey, string CoverTrackPath, DateTime SourceModifiedUtc);
