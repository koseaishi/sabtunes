namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// A word for what a song is like.
/// </summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Name">The word, such as "shoegaze".</param>
public sealed record SongTag(SongTagKind Kind, string Name);
