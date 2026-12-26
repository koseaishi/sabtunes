namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// What to do about a failed Last.fm request.
/// </summary>
public enum LastFmProblem
{
    /// <summary>Offline, or Last.fm is busy: the same request can work later.</summary>
    Temporary,

    /// <summary>The user has not approved the connection yet.</summary>
    NotApproved,

    /// <summary>The profile no longer accepts this connection: the user has to connect again.</summary>
    Disconnected,

    /// <summary>Something in the plays themselves is not accepted, now or later.</summary>
    InvalidPlay,

    /// <summary>Last.fm refused the request, such as for a wrong API key.</summary>
    Refused,
}
