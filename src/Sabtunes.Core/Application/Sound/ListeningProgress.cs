namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// How far <see cref="SongSoundService"/> is with the songs it is listening to.
/// </summary>
/// <param name="HeardCount">The songs heard so far.</param>
/// <param name="SongCount">All songs it set out to hear.</param>
public sealed record ListeningProgress(int HeardCount, int SongCount);
