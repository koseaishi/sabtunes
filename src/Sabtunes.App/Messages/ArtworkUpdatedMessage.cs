namespace Sabtunes.App.Messages;

/// <summary>
/// Sent after the artwork pass changed thumbnails on disk, so cached images are stale.
/// </summary>
public sealed record ArtworkUpdatedMessage;
