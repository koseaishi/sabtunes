namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// Keeps the connected Last.fm profile between sessions, readable only by this Windows user.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public interface ILastFmAccountStore
{
    /// <summary>Loads the profile.</summary>
    /// <returns>The profile, or <see langword="null"/> when none is connected.</returns>
    LastFmAccount? Load();

    /// <summary>Saves the profile.</summary>
    /// <param name="account">The profile, or <see langword="null"/> to forget it.</param>
    void Save(LastFmAccount? account);
}
