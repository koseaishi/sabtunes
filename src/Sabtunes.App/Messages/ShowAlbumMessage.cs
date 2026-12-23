namespace Sabtunes.App.Messages;

/// <summary>
/// Asks the main view to open an album in the album panel.
/// </summary>
/// <param name="AlbumKey">The album's key (see <c>AlbumKeys.Create</c>).</param>
public sealed record ShowAlbumMessage(string AlbumKey);
