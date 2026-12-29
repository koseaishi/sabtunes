namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// Talks to Last.fm. Every method throws <see cref="LastFmException"/> when that fails.
/// </summary>
public interface ILastFmClient
{
    /// <summary>The most plays one request can carry.</summary>
    const int BatchSize = 50;

    /// <summary>Gets the API account of Sabtunes itself, or <see langword="null"/> when this build came without one.</summary>
    LastFmApp? BuiltInApp { get; }

    /// <summary>Starts connecting a profile.</summary>
    /// <param name="app">The API account.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>A token for the user to approve in the browser.</returns>
    Task<string> GetTokenAsync(LastFmApp app, CancellationToken cancellationToken);

    /// <summary>Gets the page where the user approves a token.</summary>
    /// <param name="app">The API account.</param>
    /// <param name="token">The token.</param>
    /// <returns>The web page.</returns>
    Uri GetApprovalPage(LastFmApp app, string token);

    /// <summary>Finishes connecting, once the user approved the token.</summary>
    /// <param name="app">The API account.</param>
    /// <param name="token">The token.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The connected profile.</returns>
    Task<LastFmAccount> GetAccountAsync(LastFmApp app, string token, CancellationToken cancellationToken);

    /// <summary>Shows a song as playing now on the profile.</summary>
    /// <param name="account">The profile.</param>
    /// <param name="playing">The song.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>A task that completes once sent.</returns>
    Task SetNowPlayingAsync(LastFmAccount account, Scrobble playing, CancellationToken cancellationToken);

    /// <summary>Adds plays to the profile.</summary>
    /// <param name="account">The profile.</param>
    /// <param name="scrobbles">At most <see cref="BatchSize"/> plays.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>How many of them Last.fm chose not to count, such as very old ones.</returns>
    Task<int> ScrobbleAsync(LastFmAccount account, IReadOnlyList<Scrobble> scrobbles, CancellationToken cancellationToken);
}
