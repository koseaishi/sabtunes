namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// How scrobbling is going.
/// </summary>
/// <param name="Account">The connected profile, or <see langword="null"/>.</param>
/// <param name="WaitingCount">The plays not sent yet.</param>
/// <param name="Problem">Why the last attempt failed, or <see langword="null"/> when it worked.</param>
public sealed record ScrobbleStatus(LastFmAccount? Account, int WaitingCount, LastFmException? Problem);
