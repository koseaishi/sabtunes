namespace Sabtunes.App.ViewModels;

/// <summary>
/// Names one row of a playlist, wherever it moves.
/// </summary>
/// <param name="PlaylistId">The playlist.</param>
/// <param name="TrackPath">The song.</param>
/// <param name="Occurrence">0 the first time the song is in the playlist, 1 the second time, and so on.</param>
public readonly record struct PlaylistRowKey(long PlaylistId, string TrackPath, int Occurrence);
