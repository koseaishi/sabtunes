namespace Sabtunes.App.ViewModels;

/// <summary>
/// Picked items to add to a playlist.
/// </summary>
/// <param name="Playlist">The playlist, or <see langword="null"/> to make a new one.</param>
/// <param name="Items">The picked view models (albums, song rows, queue rows), in display order.</param>
public sealed record PlaylistAddition(PlaylistItemViewModel? Playlist, IReadOnlyList<object> Items);
