namespace Sabtunes.Plugins.Converter;

/// <summary>
/// How far a song on the list is.
/// </summary>
internal enum SongState
{
    Waiting,
    Converting,
    Done,

    /// <summary>There is a new file, but the user should know something about it.</summary>
    DoneWithProblem,

    /// <summary>Nothing was written, because there is a file with that name.</summary>
    WasThere,
    Failed,
}
