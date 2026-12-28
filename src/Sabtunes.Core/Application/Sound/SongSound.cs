namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// What a song sounds like, in a few numbers. They are only good for comparing songs with each other.
/// </summary>
/// <param name="Loudness">How loud it is on average, in decibels below full scale.</param>
/// <param name="Brightness">Where the middle of its frequencies lies, in octaves above 1 Hz.</param>
/// <param name="Pulse">How much new sound starts from moment to moment, as drums and fast notes do, in decibels.</param>
/// <param name="Major">How much more its notes fit a major key than a minor one; below 0 for minor.</param>
public sealed record SongSound(double Loudness, double Brightness, double Pulse, double Major);
