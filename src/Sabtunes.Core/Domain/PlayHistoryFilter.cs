namespace Sabtunes.Core.Domain;

/// <summary>
/// Which songs an auto-playlist takes by how they have been played.
/// </summary>
public enum PlayHistoryFilter
{
    /// <summary>Any song.</summary>
    Any,

    /// <summary>Songs never played.</summary>
    NeverPlayed,

    /// <summary>Songs played at least once.</summary>
    Played,

    /// <summary>Songs not played for a while (never played counts too).</summary>
    NotRecently,
}
