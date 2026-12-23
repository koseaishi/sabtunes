namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// An image file that might be an album's cover.
/// </summary>
/// <param name="Path">The full path of the image.</param>
/// <param name="Place">Where it lies relative to the album.</param>
public sealed record CoverCandidate(string Path, CoverPlace Place);
