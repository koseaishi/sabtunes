namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// The Last.fm profile plays are sent to.
/// </summary>
/// <param name="App">The API account the profile was connected through.</param>
/// <param name="UserName">The profile's name.</param>
/// <param name="SessionKey">What lets Sabtunes add plays to the profile. It does not expire.</param>
/// <param name="IsEnabled">Whether plays are sent.</param>
/// <param name="IsLive">Whether the profile shows what plays now and gets each play at once, not several together.</param>
public sealed record LastFmAccount(LastFmApp App, string UserName, string SessionKey, bool IsEnabled, bool IsLive = false)
{
    /// <summary>Leaves the session key out, so it never reaches a log.</summary>
    /// <returns>A text without it.</returns>
    public override string ToString() => $"{nameof(LastFmAccount)} {UserName}";
}
