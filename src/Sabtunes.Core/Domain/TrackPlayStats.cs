namespace Sabtunes.Core.Domain;

/// <summary>
/// How often and when a song was played.
/// </summary>
/// <param name="PlayCount">How many times it counted as played.</param>
/// <param name="LastPlayedUtc">When it last counted as played.</param>
public sealed record TrackPlayStats(int PlayCount, DateTime LastPlayedUtc);
