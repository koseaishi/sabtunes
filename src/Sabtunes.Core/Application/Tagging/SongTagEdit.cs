namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// A tag the user gave a song or took from it. It counts whatever the model hears.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Tag">The tag's name.</param>
/// <param name="IsAdded">Whether the song has the tag.</param>
public sealed record SongTagEdit(string Path, string Tag, bool IsAdded);
