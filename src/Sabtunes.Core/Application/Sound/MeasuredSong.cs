namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// A file whose sound was measured.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Sound">Its sound, or <see langword="null"/> when there is nothing to hear.</param>
/// <param name="TagScores">How well each tag of the model fits, or <see langword="null"/> when no model was there to tell. Empty
/// when there is nothing to hear.</param>
public sealed record MeasuredSong(SongFile File, SongSound? Sound, IReadOnlyList<float>? TagScores = null);
