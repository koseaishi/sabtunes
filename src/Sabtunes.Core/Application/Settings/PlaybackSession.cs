namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// What was queued and playing when the app closed.
/// </summary>
/// <param name="QueuePaths">The queue, as file paths.</param>
/// <param name="CurrentIndex">The index of the current track in <paramref name="QueuePaths"/>.</param>
/// <param name="PositionSeconds">How far into the current track playback was.</param>
public sealed record PlaybackSession(IReadOnlyList<string> QueuePaths, int CurrentIndex, double PositionSeconds)
{
    /// <summary>Gets the entries playback jumped past, by index. Empty in settings saved before this existed.</summary>
    public IReadOnlyList<int> PassedOver { get; init; } = [];

    /// <summary>Gets the order from before shuffling, as indexes into the queue. Empty when shuffle was off.</summary>
    public IReadOnlyList<int> OriginalOrder { get; init; } = [];
}
